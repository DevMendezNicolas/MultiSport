import React, { useState } from 'react'
import { Plus, Trash2, Users } from 'lucide-react'
import { toast } from 'sonner'
import { Sheet, SheetBody, SheetFooter, SheetHeader } from '@/components/ui/sheet'
import { NumericInput } from '@/components/ui/numeric-input'
import { cn } from '@/lib/utils'
import { extractTournamentError } from '../api/tournamentsApi'
import {
  useCreateTournamentTeam,
  useReplaceTournamentTeam,
  useUpdateTournamentTeam,
} from '../hooks/useTournaments'
import type {
  TournamentDetailResponse,
  TournamentTeamResponse,
} from '../types'
import {
  sanitizeEmail,
  sanitizePersonName,
  sanitizePhone,
} from '../utils/tournamentLabels'

export type TeamSheetMode = 'create' | 'edit' | 'replace'

interface EditablePlayerRow {
  localKey: string
  id: string | null
  fullName: string
  documentNumber: string
  phone: string
  jerseyNumber: string
  isCaptain: boolean
  isActive: boolean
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
  fullName: '',
  documentNumber: '',
  phone: '',
  jerseyNumber: '',
  isCaptain,
  isActive: true,
})

const TeamRosterFormContent: React.FC<{
  mode: TeamSheetMode
  tournament: TournamentDetailResponse
  team: TournamentTeamResponse | null
  onClose: () => void
}> = ({ mode, tournament, team, onClose }) => {
  const isEdit = mode === 'edit' && team !== null
  const isReplace = mode === 'replace' && team !== null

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
        fullName: p.fullName,
        documentNumber: p.documentNumber,
        phone: p.phone ?? '',
        jerseyNumber: p.jerseyNumber !== null ? String(p.jerseyNumber) : '',
        isCaptain: p.isCaptain,
        isActive: p.isActive,
      }))
    }
    return [buildEmptyPlayerRow(true)]
  })
  const [formError, setFormError] = useState<string | null>(null)

  const createMutation = useCreateTournamentTeam(tournament.id)
  const updateMutation = useUpdateTournamentTeam(tournament.id)
  const replaceMutation = useReplaceTournamentTeam(tournament.id)
  const isPending = createMutation.isPending || updateMutation.isPending || replaceMutation.isPending

  const activePlayersCount = players.filter((p) => p.isActive && (p.fullName.trim() || p.documentNumber.trim())).length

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

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    setFormError(null)

    const filledPlayers = players.filter((p) => p.fullName.trim() || p.documentNumber.trim())
    const incomplete = filledPlayers.some((p) => !p.fullName.trim() || !p.documentNumber.trim())
    if (incomplete) {
      setFormError('Cada jugador agregado debe tener nombre completo y DNI.')
      return
    }

    const activeDocs = filledPlayers
      .filter((p) => p.isActive)
      .map((p) => p.documentNumber.trim().replace(/\./g, '').toUpperCase())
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
              fullName: p.fullName.trim(),
              documentNumber: p.documentNumber.trim(),
              phone: p.phone.trim() || null,
              jerseyNumber: p.jerseyNumber.trim() ? Number(p.jerseyNumber) : null,
              isCaptain: p.isCaptain,
              isActive: p.isActive,
            })),
          },
        })
        toast.success('Equipo y lista de buena fe actualizados.')
      } else if (isReplace) {
        await replaceMutation.mutateAsync({
          teamId: team.id,
          payload: {
            name: name.trim(),
            captainName: captainName.trim(),
            captainPhone: captainPhone.trim(),
            captainEmail: captainEmail.trim() || null,
            registrationFeeOverride: feeOverride,
            notes: notes.trim() || null,
            players: filledPlayers.map((p) => ({
              fullName: p.fullName.trim(),
              documentNumber: p.documentNumber.trim(),
              phone: p.phone.trim() || null,
              jerseyNumber: p.jerseyNumber.trim() ? Number(p.jerseyNumber) : null,
              isCaptain: p.isCaptain,
            })),
          },
        })
        toast.success(`Equipo reemplazado. ${name.trim()} hereda puntos y reservas futuras.`)
      } else {
        await createMutation.mutateAsync({
          name: name.trim(),
          captainName: captainName.trim(),
          captainPhone: captainPhone.trim(),
          captainEmail: captainEmail.trim() || null,
          groupId: groupId || null,
          seedNumber: parsedSeed && !Number.isNaN(parsedSeed) ? parsedSeed : null,
          registrationFeeOverride: feeOverride,
          notes: notes.trim() || null,
          players: filledPlayers.map((p) => ({
            fullName: p.fullName.trim(),
            documentNumber: p.documentNumber.trim(),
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
              Cupo por equipo: {tournament.minPlayersPerTeam} a {tournament.maxPlayersPerTeam} jugadores · DNI único
            </p>
          </div>
        </div>
      </SheetHeader>

      <SheetBody className="space-y-5">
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
            <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Nombre del equipo *</label>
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
              <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Capitán / Delegado *</label>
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
                  className="w-full text-base sm:text-sm rounded-xl border border-[#31343E] bg-[#22242B] px-3 py-2.5 text-[#F2F3F5] focus:border-[#258653] outline-hidden cursor-pointer"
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

        {/* Lista de Buena Fe */}
        <div className="space-y-3 pt-4 border-t border-[#31343E]">
          <div className="flex items-center justify-between gap-2">
            <div>
              <h3 className="text-sm font-bold text-[#F2F3F5]">Lista de Buena Fe</h3>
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
                  row.isActive
                    ? 'bg-[#22242B] border-[#31343E]'
                    : 'bg-[#17181C] border-[#31343E]/50 opacity-65'
                )}
              >
                <div className="grid grid-cols-1 sm:grid-cols-12 gap-2">
                  <input
                    type="text"
                    value={row.fullName}
                    onChange={(e) => handleUpdatePlayer(row.localKey, { fullName: sanitizePersonName(e.target.value) })}
                    placeholder="Nombre y apellido *"
                    className="sm:col-span-5 text-base sm:text-sm rounded-lg border border-[#31343E] bg-[#17181C] px-3 py-2 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
                  />
                  <input
                    type="text"
                    value={row.documentNumber}
                    onChange={(e) =>
                      handleUpdatePlayer(row.localKey, {
                        documentNumber: e.target.value.replace(/[^a-zA-Z0-9.-]/g, ''),
                      })
                    }
                    placeholder="DNI *"
                    className="sm:col-span-3 text-base sm:text-sm font-mono rounded-lg border border-[#31343E] bg-[#17181C] px-3 py-2 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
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
          disabled={isPending}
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
