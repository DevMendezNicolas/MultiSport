import React, { useState } from 'react'
import {
  AlertCircle,
  CheckCircle2,
  Info,
  Loader2,
  Plus,
  Search,
  Trash2,
  UserCheck,
  Users,
} from 'lucide-react'
import { toast } from 'sonner'
import { Sheet, SheetBody, SheetFooter, SheetHeader } from '@/components/ui/sheet'
import { NumericInput } from '@/components/ui/numeric-input'
import { cn } from '@/lib/utils'
import { extractTournamentError, tournamentsApi } from '../api/tournamentsApi'
import {
  useCreateTournamentTeam,
  useReplaceTournamentTeam,
  useReusableTournamentTeams,
  useUpdateTournamentTeam,
} from '../hooks/useTournaments'
import type {
  CatalogTeamSummaryResponse,
  PlayerLookupResponse,
  TournamentDetailResponse,
  TournamentTeamResponse,
} from '../types'
import {
  isValidStrictDni,
  normalizeDni,
  sanitizeEmail,
  sanitizePersonName,
  sanitizePhone,
} from '../utils/tournamentLabels'

export type TeamSheetMode = 'create' | 'edit' | 'replace'

type RowLookupState =
  | { status: 'idle' }
  | { status: 'loading' }
  | { status: 'invalid'; message: string }
  | { status: 'not_found' }
  | { status: 'found'; result: PlayerLookupResponse }
  | { status: 'linked'; fullName: string; currentTeamNames: string[] }
  | { status: 'already_in_tournament'; result: PlayerLookupResponse }
  | { status: 'error'; message: string }

interface EditablePlayerRow {
  localKey: string
  id: string | null
  playerId: string | null
  originalDocumentNumber: string | null
  fullName: string
  documentNumber: string
  phone: string
  jerseyNumber: string
  isCaptain: boolean
  isActive: boolean
  lookup: RowLookupState
}

interface TeamRosterSheetProps {
  isOpen: boolean
  mode: TeamSheetMode
  tournament: TournamentDetailResponse
  team: TournamentTeamResponse | null
  onClose: () => void
}

const buildEmptyPlayerRow = (isCaptain = false): EditablePlayerRow => ({
  localKey: crypto.randomUUID(),
  id: null,
  playerId: null,
  originalDocumentNumber: null,
  fullName: '',
  documentNumber: '',
  phone: '',
  jerseyNumber: '',
  isCaptain,
  isActive: true,
  lookup: { status: 'idle' },
})

const TeamRosterFormContent: React.FC<{
  mode: TeamSheetMode
  tournament: TournamentDetailResponse
  team: TournamentTeamResponse | null
  onClose: () => void
}> = ({ mode, tournament, team, onClose }) => {
  const isEdit = mode === 'edit' && team !== null
  const isReplace = mode === 'replace' && team !== null

  const [registrationOrigin, setRegistrationOrigin] = useState<'new' | 'reuse'>('new')
  const [teamSearch, setTeamSearch] = useState('')
  const [selectedMasterTeam, setSelectedMasterTeam] = useState<CatalogTeamSummaryResponse | null>(null)
  const [isLoadingMasterDetail, setIsLoadingMasterDetail] = useState(false)

  const [name, setName] = useState(isEdit ? team.name : '')
  const [captainName, setCaptainName] = useState(isEdit ? team.captainName : '')
  const [captainPhone, setCaptainPhone] = useState(isEdit ? team.captainPhone : '')
  const [captainEmail, setCaptainEmail] = useState(isEdit ? (team.captainEmail ?? '') : '')
  const [groupId, setGroupId] = useState<string>(isEdit ? (team.groupId ?? '') : '')
  const [seedNumber, setSeedNumber] = useState<string>(isEdit && team.seedNumber ? String(team.seedNumber) : '')
  const [useCustomFee, setUseCustomFee] = useState<boolean>(
    isEdit && team.registrationFee !== tournament.registrationFeePerTeam
  )
  const [registrationFeeOverride, setRegistrationFeeOverride] = useState<number>(
    isEdit ? team.registrationFee : tournament.registrationFeePerTeam
  )
  const [notes, setNotes] = useState(isEdit ? (team.notes ?? '') : '')
  const [players, setPlayers] = useState<EditablePlayerRow[]>(() => {
    if (isEdit && team.players.length > 0) {
      return team.players.map((p) => ({
        localKey: p.id,
        id: p.id,
        playerId: p.playerId ?? null,
        originalDocumentNumber: p.documentNumber,
        fullName: p.fullName,
        documentNumber: p.documentNumber,
        phone: p.phone ?? '',
        jerseyNumber: p.jerseyNumber !== null ? String(p.jerseyNumber) : '',
        isCaptain: p.isCaptain,
        isActive: p.isActive,
        lookup: { status: 'idle' },
      }))
    }
    return [buildEmptyPlayerRow(true)]
  })
  const [formError, setFormError] = useState<string | null>(null)

  const { data: reusableTeams = [], isLoading: isLoadingReusable } = useReusableTournamentTeams(
    tournament.id,
    teamSearch,
    !isEdit && registrationOrigin === 'reuse'
  )

  const createMutation = useCreateTournamentTeam(tournament.id)
  const updateMutation = useUpdateTournamentTeam(tournament.id)
  const replaceMutation = useReplaceTournamentTeam(tournament.id)
  const isPending = createMutation.isPending || updateMutation.isPending || replaceMutation.isPending

  const activePlayersCount = players.filter((p) => p.isActive && (p.fullName.trim() || p.documentNumber.trim())).length

  const handleSwitchOrigin = (nextOrigin: 'new' | 'reuse') => {
    setRegistrationOrigin(nextOrigin)
    setFormError(null)
    if (nextOrigin === 'new') {
      setSelectedMasterTeam(null)
    }
  }

  const handleSelectReusableTeam = async (summary: CatalogTeamSummaryResponse) => {
    if (summary.alreadyRegisteredInTournament) {
      return
    }
    setFormError(null)
    setSelectedMasterTeam(summary)
    setIsLoadingMasterDetail(true)
    try {
      const detail = await tournamentsApi.getCatalogTeamDetail(summary.id)
      setName(detail.name)
      setCaptainName(detail.defaultCaptainName)
      setCaptainPhone(detail.defaultCaptainPhone)
      setCaptainEmail(detail.defaultCaptainEmail ?? '')
      setNotes(detail.notes ?? '')

      if (detail.habitualRoster.length > 0) {
        setPlayers(
          detail.habitualRoster.map((p) => ({
            localKey: crypto.randomUUID(),
            id: null,
            playerId: p.playerId,
            originalDocumentNumber: p.documentNumber,
            fullName: p.fullName,
            documentNumber: p.documentNumber,
            phone: p.phone ?? '',
            jerseyNumber: p.defaultJerseyNumber !== null ? String(p.defaultJerseyNumber) : '',
            isCaptain: p.isCaptain,
            isActive: true,
            lookup: {
              status: 'linked',
              fullName: p.fullName,
              currentTeamNames: [detail.name],
            },
          }))
        )
      } else {
        setPlayers([buildEmptyPlayerRow(true)])
      }
    } catch (error) {
      setFormError(extractTournamentError(error, 'No se pudo cargar el plantel del equipo seleccionado.').message)
    } finally {
      setIsLoadingMasterDetail(false)
    }
  }

  const handleAddPlayer = () => {
    if (players.filter((p) => p.isActive).length >= tournament.maxPlayersPerTeam) {
      toast.error(`El máximo permitido es de ${tournament.maxPlayersPerTeam} jugadores activos.`)
      return
    }
    setPlayers((prev) => [...prev, buildEmptyPlayerRow(false)])
  }

  const handleUpdatePlayer = (localKey: string, patch: Partial<EditablePlayerRow>) => {
    setPlayers((prev) =>
      prev.map((row) => {
        if (patch.isCaptain === true) {
          return row.localKey === localKey ? { ...row, ...patch, isCaptain: true } : { ...row, isCaptain: false }
        }
        return row.localKey === localKey ? { ...row, ...patch } : row
      })
    )
  }

  const handleRemovePlayer = (localKey: string) => {
    setPlayers((prev) => prev.filter((row) => row.localKey !== localKey))
  }

  const handleLookupDni = async (row: EditablePlayerRow) => {
    const normalized = normalizeDni(row.documentNumber)
    if (!normalized) {
      handleUpdatePlayer(row.localKey, { lookup: { status: 'idle' } })
      return
    }

    // Si es un jugador existente cuyo DNI no cambió (ej. documento legacy), no forzar búsqueda ni error de formato.
    if (row.id && row.originalDocumentNumber && normalizeDni(row.originalDocumentNumber) === normalized) {
      return
    }

    if (!isValidStrictDni(normalized)) {
      handleUpdatePlayer(row.localKey, {
        playerId: null,
        lookup: {
          status: 'invalid',
          message: 'El DNI debe tener exactamente 8 dígitos numéricos (sin puntos ni letras).',
        },
      })
      return
    }

    handleUpdatePlayer(row.localKey, {
      documentNumber: normalized,
      lookup: { status: 'loading' },
    })

    try {
      const result = await tournamentsApi.lookupPlayerByDni(normalized, tournament.id)
      if (!result.found) {
        handleUpdatePlayer(row.localKey, {
          playerId: null,
          lookup: { status: 'not_found' },
        })
        return
      }

      if (result.alreadyInTournament) {
        handleUpdatePlayer(row.localKey, {
          playerId: null,
          lookup: { status: 'already_in_tournament', result },
        })
        return
      }

      handleUpdatePlayer(row.localKey, {
        lookup: { status: 'found', result },
      })
    } catch (error) {
      const parsed = extractTournamentError(error, 'No se pudo verificar el DNI. Reintentá antes de guardar.')
      handleUpdatePlayer(row.localKey, {
        lookup: { status: 'error', message: parsed.message },
      })
    }
  }

  const handleLinkFoundPlayer = (localKey: string, result: PlayerLookupResponse) => {
    if (!result.playerId || !result.fullName) return
    handleUpdatePlayer(localKey, {
      playerId: result.playerId,
      fullName: result.fullName,
      documentNumber: result.documentNumber ?? '',
      phone: result.phone ?? '',
      originalDocumentNumber: result.documentNumber ?? null,
      lookup: {
        status: 'linked',
        fullName: result.fullName,
        currentTeamNames: result.currentTeamNames,
      },
    })
  }

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    setFormError(null)

    if (!isEdit && registrationOrigin === 'reuse' && !selectedMasterTeam) {
      setFormError('Seleccioná un equipo existente de la lista o cambiá a "Crear equipo nuevo".')
      return
    }

    const filledPlayers = players.filter((p) => p.fullName.trim() || p.documentNumber.trim())
    const incomplete = filledPlayers.some((p) => !p.fullName.trim() || !p.documentNumber.trim())
    if (incomplete) {
      setFormError('Cada jugador agregado debe tener nombre completo y DNI.')
      return
    }

    const hasBlockedLookup = filledPlayers.some(
      (p) => p.lookup.status === 'already_in_tournament' || p.lookup.status === 'error'
    )
    if (hasBlockedLookup) {
      setFormError('Revisá las alertas de DNI pendientes antes de guardar el equipo.')
      return
    }

    for (const p of filledPlayers) {
      const normalized = normalizeDni(p.documentNumber)
      const isUnchangedExisting =
        Boolean(p.originalDocumentNumber) && normalizeDni(p.originalDocumentNumber!) === normalized
      if (!isUnchangedExisting && !isValidStrictDni(normalized)) {
        setFormError(
          `El DNI de ${p.fullName.trim()} debe contener exactamente 8 dígitos numéricos (sin letras, puntos ni espacios).`
        )
        return
      }
    }

    const activeDocs = filledPlayers
      .filter((p) => p.isActive)
      .map((p) => normalizeDni(p.documentNumber))
    if (new Set(activeDocs).size !== activeDocs.length) {
      setFormError('Hay documentos (DNI) repetidos dentro de la lista de buena fe.')
      return
    }

    if (activeDocs.length > tournament.maxPlayersPerTeam) {
      setFormError(`No puede superar el máximo de ${tournament.maxPlayersPerTeam} jugadores activos.`)
      return
    }

    const parsedSeed = seedNumber.trim() ? Number(seedNumber) : null
    const feeOverride = useCustomFee ? registrationFeeOverride : null
    const masterTeamIdToSend =
      !isEdit && registrationOrigin === 'reuse' ? (selectedMasterTeam?.id ?? null) : null

    try {
      if (isEdit) {
        await updateMutation.mutateAsync({
          teamId: team.id,
          payload: {
            name: name.trim(),
            captainName: captainName.trim(),
            captainPhone: captainPhone.trim(),
            captainEmail: captainEmail.trim() || null,
            groupId: groupId || null,
            seedNumber: parsedSeed && !Number.isNaN(parsedSeed) ? parsedSeed : null,
            registrationFeeOverride: feeOverride,
            notes: notes.trim() || null,
            players: filledPlayers.map((p) => ({
              id: p.id,
              playerId: p.playerId,
              fullName: p.fullName.trim(),
              documentNumber: normalizeDni(p.documentNumber),
              phone: p.phone.trim() || null,
              jerseyNumber: p.jerseyNumber.trim() ? Number(p.jerseyNumber) : null,
              isCaptain: p.isCaptain,
              isActive: p.isActive,
            })),
          },
        })
        toast.success('Equipo y lista de buena fe del torneo actualizados.')
      } else if (isReplace) {
        await replaceMutation.mutateAsync({
          teamId: team.id,
          payload: {
            masterTeamId: masterTeamIdToSend,
            name: name.trim(),
            captainName: captainName.trim(),
            captainPhone: captainPhone.trim(),
            captainEmail: captainEmail.trim() || null,
            registrationFeeOverride: feeOverride,
            notes: notes.trim() || null,
            players: filledPlayers.map((p) => ({
              playerId: p.playerId,
              fullName: p.fullName.trim(),
              documentNumber: normalizeDni(p.documentNumber),
              phone: p.phone.trim() || null,
              jerseyNumber: p.jerseyNumber.trim() ? Number(p.jerseyNumber) : null,
              isCaptain: p.isCaptain,
            })),
          },
        })
        toast.success(`Equipo reemplazado. ${name.trim()} hereda puntos y reservas futuras.`)
      } else {
        await createMutation.mutateAsync({
          masterTeamId: masterTeamIdToSend,
          name: name.trim(),
          captainName: captainName.trim(),
          captainPhone: captainPhone.trim(),
          captainEmail: captainEmail.trim() || null,
          groupId: groupId || null,
          seedNumber: parsedSeed && !Number.isNaN(parsedSeed) ? parsedSeed : null,
          registrationFeeOverride: feeOverride,
          notes: notes.trim() || null,
          players: filledPlayers.map((p) => ({
            playerId: p.playerId,
            fullName: p.fullName.trim(),
            documentNumber: normalizeDni(p.documentNumber),
            phone: p.phone.trim() || null,
            jerseyNumber: p.jerseyNumber.trim() ? Number(p.jerseyNumber) : null,
            isCaptain: p.isCaptain,
          })),
        })
        toast.success('Equipo inscripto correctamente.')
      }
      onClose()
    } catch (error) {
      const parsed = extractTournamentError(error, 'No se pudo guardar el equipo.')
      setFormError(parsed.message)
    }
  }

  const title = isEdit
    ? `Editar ${team.name}`
    : isReplace
      ? `Reemplazar a ${team.name}`
      : 'Inscribir Equipo'

  return (
    <form onSubmit={handleSubmit} className="flex flex-col h-full">
      <SheetHeader onClose={onClose}>
        <div className="flex items-center gap-3">
          <div className="h-10 w-10 rounded-xl bg-[#22242B] border border-[#31343E] flex items-center justify-center text-[#258653]">
            <Users className="h-5 w-5" strokeWidth={1.75} />
          </div>
          <div className="min-w-0">
            <h2 className="text-lg font-headline font-bold text-[#F2F3F5] truncate">{title}</h2>
            <p className="text-xs text-[#9497A1]">
              {tournament.sportName} · Cupo: {tournament.minPlayersPerTeam} a {tournament.maxPlayersPerTeam} jugadores · DNI 8 dígitos
            </p>
          </div>
        </div>
      </SheetHeader>

      <SheetBody className="space-y-5">
        {!isEdit && (
          <div className="grid grid-cols-2 gap-2 p-1 rounded-xl bg-[#16181D] border border-[#31343E]">
            <button
              type="button"
              onClick={() => handleSwitchOrigin('new')}
              className={cn(
                'min-h-[42px] px-3 py-2 rounded-lg text-xs font-bold transition-colors cursor-pointer',
                registrationOrigin === 'new'
                  ? 'bg-[#258653] text-white'
                  : 'text-[#9497A1] hover:text-[#F2F3F5]'
              )}
            >
              Crear equipo nuevo
            </button>
            <button
              type="button"
              onClick={() => handleSwitchOrigin('reuse')}
              className={cn(
                'min-h-[42px] px-3 py-2 rounded-lg text-xs font-bold transition-colors cursor-pointer',
                registrationOrigin === 'reuse'
                  ? 'bg-[#258653] text-white'
                  : 'text-[#9497A1] hover:text-[#F2F3F5]'
              )}
            >
              Reutilizar equipo existente
            </button>
          </div>
        )}

        {!isEdit && registrationOrigin === 'reuse' && (
          <div className="space-y-3 p-4 rounded-xl bg-[#16181D] border border-[#31343E]">
            <div className="relative">
              <Search className="h-4 w-4 text-[#9497A1] absolute left-3 top-1/2 -translate-y-1/2" strokeWidth={1.75} />
              <input
                type="text"
                value={teamSearch}
                onChange={(e) => setTeamSearch(e.target.value)}
                placeholder={`Buscar equipo de ${tournament.sportName} por nombre o capitán...`}
                className="w-full text-base sm:text-sm rounded-xl border border-[#31343E] bg-[#22242B] pl-9 pr-3.5 py-2.5 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
              />
            </div>

            {isLoadingReusable ? (
              <div className="flex items-center gap-2 text-xs text-[#9497A1] py-2">
                <Loader2 className="h-4 w-4 animate-spin text-[#258653]" />
                <span>Buscando equipos compatibles de {tournament.sportName}...</span>
              </div>
            ) : reusableTeams.length === 0 ? (
              <p className="text-xs text-[#9497A1] py-2">
                No se encontraron equipos registrados para <strong>{tournament.sportName}</strong> en tu complejo.
              </p>
            ) : (
              <div className="max-h-48 overflow-y-auto space-y-2 pr-1">
                {reusableTeams.map((item) => {
                  const isSelected = selectedMasterTeam?.id === item.id
                  return (
                    <button
                      key={item.id}
                      type="button"
                      disabled={item.alreadyRegisteredInTournament || isLoadingMasterDetail}
                      onClick={() => handleSelectReusableTeam(item)}
                      className={cn(
                        'w-full text-left p-3 rounded-xl border transition-colors flex items-center justify-between gap-3',
                        item.alreadyRegisteredInTournament
                          ? 'bg-[#1D1F26] border-[#31343E]/60 opacity-60 cursor-not-allowed'
                          : isSelected
                            ? 'bg-[#164734]/40 border-[#258653] cursor-pointer'
                            : 'bg-[#22242B] border-[#31343E] hover:border-[#258653]/60 cursor-pointer'
                      )}
                    >
                      <div className="min-w-0">
                        <p className="text-sm font-bold text-[#F2F3F5] truncate">{item.name}</p>
                        <p className="text-xs text-[#9497A1] truncate">
                          Cap. habitual: {item.defaultCaptainName} · {item.activePlayersCount} jug. · {item.tournamentsPlayedCount} torneo(s)
                        </p>
                      </div>
                      {item.alreadyRegisteredInTournament ? (
                        <span className="shrink-0 px-2 py-0.5 rounded-md text-[11px] font-semibold bg-[#22242B] border border-[#31343E] text-[#9497A1]">
                          Ya inscripto
                        </span>
                      ) : isSelected ? (
                        <CheckCircle2 className="h-4 w-4 text-[#4ADE80] shrink-0" />
                      ) : null}
                    </button>
                  )
                })}
              </div>
            )}

            {isLoadingMasterDetail && (
              <div className="flex items-center gap-2 text-xs text-[#4ADE80]">
                <Loader2 className="h-3.5 w-3.5 animate-spin" />
                <span>Cargando plantel habitual del equipo...</span>
              </div>
            )}

            {selectedMasterTeam && !isLoadingMasterDetail && (
              <div className="flex items-start gap-2 rounded-lg bg-[#22242B] border border-[#31343E] p-2.5 text-xs text-[#9497A1]">
                <Info className="h-4 w-4 text-[#258653] shrink-0 mt-0.5" strokeWidth={1.75} />
                <span>
                  Se precargó el plantel habitual de <strong className="text-[#F2F3F5]">{selectedMasterTeam.name}</strong>.
                  Los ajustes de capitán o jugadores que hagas aquí aplican <strong>solo a este torneo</strong> y no alteran
                  torneos anteriores ni el plantel base del equipo.
                </span>
              </div>
            )}
          </div>
        )}

        {isEdit && (
          <div className="flex items-start gap-2 rounded-xl bg-[#22242B] border border-[#31343E] p-3 text-xs text-[#9497A1]">
            <Info className="h-4 w-4 text-[#258653] shrink-0 mt-0.5" strokeWidth={1.75} />
            <span>
              Los cambios realizados en esta pantalla afectan únicamente la participación de este equipo en el torneo actual.
            </span>
          </div>
        )}

        {isReplace && (
          <div className="p-3.5 rounded-xl bg-[#22242B] border border-[#258653]/50 text-xs text-[#F2F3F5]">
            El nuevo equipo ocupará el lugar de <strong>{team.name}</strong> en la tabla y heredará automáticamente
            sus puntos, zona y partidos/canchas futuros sin modificar los pagos históricos.
          </div>
        )}

        {formError && (
          <div className="p-3.5 rounded-xl bg-red-950/30 border border-red-500/40 text-xs text-red-300 font-medium">
            {formError}
          </div>
        )}

        <div className="space-y-3.5">
          <div>
            <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Nombre del equipo en este torneo *</label>
            <input
              type="text"
              required
              maxLength={120}
              value={name}
              onChange={(e) => setName(e.target.value)}
              placeholder="Ej: Los Pinos FC"
              className="w-full text-base sm:text-sm rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5] focus:border-[#258653] focus:ring-1 focus:ring-[#258653] outline-hidden"
            />
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <div>
              <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Capitán / Delegado del torneo *</label>
              <input
                type="text"
                required
                maxLength={150}
                value={captainName}
                onChange={(e) => setCaptainName(sanitizePersonName(e.target.value))}
                placeholder="Juan Pérez"
                className="w-full text-base sm:text-sm rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
              />
            </div>
            <div>
              <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Teléfono WhatsApp *</label>
              <input
                type="tel"
                required
                maxLength={50}
                value={captainPhone}
                onChange={(e) => setCaptainPhone(sanitizePhone(e.target.value))}
                placeholder="+5491134567890"
                className="w-full text-base sm:text-sm font-mono rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
              />
            </div>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <div>
              <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Correo electrónico</label>
              <input
                type="email"
                maxLength={255}
                value={captainEmail}
                onChange={(e) => setCaptainEmail(sanitizeEmail(e.target.value))}
                placeholder="delegado@ejemplo.com"
                className="w-full text-base sm:text-sm rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
              />
            </div>
            {!isReplace && tournament.groups.length > 0 && (
              <div>
                <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Zona asignada</label>
                <select
                  value={groupId}
                  onChange={(e) => setGroupId(e.target.value)}
                  className="w-full text-base sm:text-sm rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5] focus:border-[#258653] outline-hidden cursor-pointer"
                >
                  <option value="">Sin asignar (sorteo)</option>
                  {tournament.groups.map((g) => (
                    <option key={g.id} value={g.id}>
                      {g.name}
                    </option>
                  ))}
                </select>
              </div>
            )}
            {!isReplace && tournament.format === 'knockout' && (
              <div>
                <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Cabeza de serie (Seed)</label>
                <input
                  type="number"
                  min={1}
                  max={64}
                  value={seedNumber}
                  onChange={(e) => setSeedNumber(e.target.value)}
                  placeholder="Opcional"
                  className="w-full text-base sm:text-sm font-mono rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
                />
              </div>
            )}
          </div>

          <div className="p-3.5 rounded-xl bg-[#22242B] border border-[#31343E] space-y-2.5">
            <label className="flex items-center gap-2.5 text-sm font-medium text-[#F2F3F5] cursor-pointer">
              <input
                type="checkbox"
                checked={useCustomFee}
                onChange={(e) => setUseCustomFee(e.target.checked)}
                className="h-4 w-4 accent-[#258653] rounded cursor-pointer"
              />
              <span>Definir inscripción diferenciada (estándar: ${tournament.registrationFeePerTeam.toLocaleString('es-AR')})</span>
            </label>
            {useCustomFee && (
              <NumericInput
                min={0}
                allowZero
                value={registrationFeeOverride}
                onChange={(val) => setRegistrationFeeOverride(Math.max(0, val))}
                className="w-full text-base sm:text-sm font-mono font-bold rounded-xl border border-[#31343E] bg-[#17181C] px-3.5 py-2 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
              />
            )}
          </div>
        </div>

        {/* Lista de Buena Fe con búsqueda por DNI */}
        <div className="space-y-3 pt-4 border-t border-[#31343E]">
          <div className="flex items-center justify-between gap-2">
            <div>
              <h3 className="text-sm font-bold text-[#F2F3F5]">Lista de Buena Fe del Torneo</h3>
              <p className="text-xs text-[#9497A1]">
                {activePlayersCount} / {tournament.maxPlayersPerTeam} activos
                {activePlayersCount < tournament.minPlayersPerTeam
                  ? ` (faltan ${tournament.minPlayersPerTeam - activePlayersCount} para iniciar fixture)`
                  : ''}
              </p>
            </div>
            <button
              type="button"
              onClick={handleAddPlayer}
              className="min-h-[44px] px-3.5 py-2 rounded-xl bg-[#258653] hover:bg-[#1E6E44] text-white text-xs font-bold inline-flex items-center gap-1.5 transition-colors cursor-pointer"
            >
              <Plus className="h-4 w-4" strokeWidth={2} />
              <span>Agregar jugador</span>
            </button>
          </div>

          <div className="space-y-2.5">
            {players.map((row) => (
              <div
                key={row.localKey}
                className={cn(
                  'p-3 rounded-xl border space-y-2.5',
                  row.lookup.status === 'already_in_tournament' || row.lookup.status === 'invalid' || row.lookup.status === 'error'
                    ? 'bg-red-950/15 border-red-500/40'
                    : row.isActive
                      ? 'bg-[#22242B] border-[#31343E]'
                      : 'bg-[#17181C] border-[#31343E]/50 opacity-65'
                )}
              >
                <div className="grid grid-cols-1 sm:grid-cols-12 gap-2">
                  <div className="sm:col-span-4 flex items-center gap-1">
                    <input
                      type="text"
                      inputMode="numeric"
                      maxLength={12}
                      value={row.documentNumber}
                      onChange={(e) => {
                        const raw = e.target.value.replace(/[^0-9a-zA-Z]/g, '')
                        handleUpdatePlayer(row.localKey, {
                          documentNumber: raw,
                          playerId: null,
                          lookup: { status: 'idle' },
                        })
                      }}
                      onBlur={() => handleLookupDni(row)}
                      placeholder="DNI (8 dígitos) *"
                      className="w-full text-base sm:text-sm font-mono rounded-lg border border-[#31343E] bg-[#17181C] px-3 py-2 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
                    />
                    <button
                      type="button"
                      onClick={() => handleLookupDni(row)}
                      disabled={row.lookup.status === 'loading'}
                      title="Verificar DNI en el complejo"
                      className="min-h-[38px] min-w-[38px] shrink-0 rounded-lg border border-[#31343E] bg-[#17181C] hover:border-[#258653] text-[#9497A1] hover:text-[#F2F3F5] flex items-center justify-center cursor-pointer"
                    >
                      {row.lookup.status === 'loading' ? (
                        <Loader2 className="h-3.5 w-3.5 animate-spin text-[#258653]" />
                      ) : (
                        <Search className="h-3.5 w-3.5" strokeWidth={1.75} />
                      )}
                    </button>
                  </div>

                  <input
                    type="text"
                    value={row.fullName}
                    onChange={(e) => handleUpdatePlayer(row.localKey, { fullName: sanitizePersonName(e.target.value) })}
                    placeholder="Nombre y apellido *"
                    className="sm:col-span-4 text-base sm:text-sm rounded-lg border border-[#31343E] bg-[#17181C] px-3 py-2 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
                  />
                  <input
                    type="tel"
                    value={row.phone}
                    onChange={(e) => handleUpdatePlayer(row.localKey, { phone: sanitizePhone(e.target.value) })}
                    placeholder="Teléfono"
                    className="sm:col-span-2 text-base sm:text-sm font-mono rounded-lg border border-[#31343E] bg-[#17181C] px-2.5 py-2 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
                  />
                  <input
                    type="number"
                    min={0}
                    max={999}
                    value={row.jerseyNumber}
                    onChange={(e) => handleUpdatePlayer(row.localKey, { jerseyNumber: e.target.value })}
                    placeholder="N°"
                    className="sm:col-span-2 text-base sm:text-sm font-mono rounded-lg border border-[#31343E] bg-[#17181C] px-2.5 py-2 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
                  />
                </div>

                {/* Feedback inline de verificación por DNI */}
                {row.lookup.status === 'found' && (
                  <div className="flex flex-wrap items-center justify-between gap-2 rounded-lg bg-[#164734]/40 border border-[#258653] px-3 py-2 text-xs">
                    <div className="flex items-center gap-2 text-[#F2F3F5] min-w-0">
                      <UserCheck className="h-4 w-4 text-[#4ADE80] shrink-0" />
                      <span className="truncate">
                        Jugador existente: <strong>{row.lookup.result.fullName}</strong>
                        {row.lookup.result.currentTeamNames.length > 0
                          ? ` (${row.lookup.result.currentTeamNames.join(', ')})`
                          : ''}
                      </span>
                    </div>
                    <button
                      type="button"
                      onClick={() => handleLinkFoundPlayer(row.localKey, row.lookup.status === 'found' ? row.lookup.result : { found: false, playerId: null, fullName: null, documentNumber: null, phone: null, alreadyInTournament: false, registeredTeamNameInTournament: null, currentTeamNames: [] })}
                      className="px-2.5 py-1 rounded-md bg-[#258653] hover:bg-[#1E6E44] text-white font-bold cursor-pointer shrink-0"
                    >
                      Vincular jugador
                    </button>
                  </div>
                )}

                {row.lookup.status === 'linked' && (
                  <div className="flex items-center gap-1.5 text-[11px] text-[#4ADE80]">
                    <CheckCircle2 className="h-3.5 w-3.5 shrink-0" />
                    <span>
                      Vinculado a jugador registrado ({row.lookup.fullName})
                    </span>
                  </div>
                )}

                {row.lookup.status === 'already_in_tournament' && (
                  <div className="flex items-center gap-1.5 text-xs text-red-300 font-medium">
                    <AlertCircle className="h-3.5 w-3.5 shrink-0" />
                    <span>
                      {row.lookup.result.fullName} ya está inscripto en este torneo en{' '}
                      <strong>{row.lookup.result.registeredTeamNameInTournament ?? 'otro equipo'}</strong>.
                    </span>
                  </div>
                )}

                {row.lookup.status === 'not_found' && (
                  <p className="text-[11px] text-[#9497A1]">
                    DNI disponible: se registrará como nuevo jugador en el complejo al guardar.
                  </p>
                )}

                {(row.lookup.status === 'invalid' || row.lookup.status === 'error') && (
                  <div className="flex items-center gap-1.5 text-xs text-red-300 font-medium">
                    <AlertCircle className="h-3.5 w-3.5 shrink-0" />
                    <span>{row.lookup.message}</span>
                  </div>
                )}

                <div className="flex items-center justify-between text-xs">
                  <div className="flex items-center gap-4">
                    <label className="inline-flex items-center gap-1.5 text-[#9497A1] cursor-pointer">
                      <input
                        type="checkbox"
                        checked={row.isCaptain}
                        onChange={(e) => handleUpdatePlayer(row.localKey, { isCaptain: e.target.checked })}
                        className="h-4 w-4 accent-[#258653] cursor-pointer"
                      />
                      <span>Capitán</span>
                    </label>
                    {isEdit && row.id && (
                      <label className="inline-flex items-center gap-1.5 text-[#9497A1] cursor-pointer">
                        <input
                          type="checkbox"
                          checked={row.isActive}
                          onChange={(e) => handleUpdatePlayer(row.localKey, { isActive: e.target.checked })}
                          className="h-4 w-4 accent-[#258653] cursor-pointer"
                        />
                        <span>Habilitado</span>
                      </label>
                    )}
                  </div>
                  <button
                    type="button"
                    onClick={() => handleRemovePlayer(row.localKey)}
                    className="p-1.5 text-[#9497A1] hover:text-red-400 transition-colors cursor-pointer"
                    aria-label="Quitar jugador"
                  >
                    <Trash2 className="h-4 w-4" strokeWidth={1.75} />
                  </button>
                </div>
              </div>
            ))}
          </div>
        </div>

        <div>
          <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Notas u observaciones</label>
          <textarea
            rows={2}
            value={notes}
            onChange={(e) => setNotes(e.target.value)}
            placeholder="Preferencia horaria, color de camiseta..."
            className="w-full text-base sm:text-sm rounded-xl border border-[#31343E] bg-[#22242B] p-3 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
          />
        </div>
      </SheetBody>

      <SheetFooter>
        <button
          type="button"
          onClick={onClose}
          disabled={isPending}
          className="min-h-[44px] px-4 rounded-xl border border-[#31343E] bg-[#22242B] text-xs font-bold text-[#9497A1] hover:text-white cursor-pointer"
        >
          Cancelar
        </button>
        <button
          type="submit"
          disabled={isPending || isLoadingMasterDetail}
          className="min-h-[44px] px-6 rounded-xl bg-[#258653] hover:bg-[#1E6E44] text-white text-xs font-bold transition-colors disabled:opacity-50 cursor-pointer"
        >
          {isPending ? 'Guardando...' : isReplace ? 'Confirmar Reemplazo' : isEdit ? 'Guardar Cambios' : 'Inscribir Equipo'}
        </button>
      </SheetFooter>
    </form>
  )
}

export const TeamRosterSheet: React.FC<TeamRosterSheetProps> = ({
  isOpen,
  mode,
  tournament,
  team,
  onClose,
}) => (
  <Sheet isOpen={isOpen} onClose={onClose} side="right" className="lg:max-w-2xl">
    {isOpen && (
      <TeamRosterFormContent
        key={`${mode}-${team?.id ?? 'new'}`}
        mode={mode}
        tournament={tournament}
        team={team}
        onClose={onClose}
      />
    )}
  </Sheet>
)
