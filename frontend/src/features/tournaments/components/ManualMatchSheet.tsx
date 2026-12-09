import React, { useState } from 'react'
import { AlertTriangle, Shuffle } from 'lucide-react'
import { toast } from 'sonner'
import { Sheet, SheetBody, SheetFooter, SheetHeader } from '@/components/ui/sheet'
import { extractTournamentError } from '../api/tournamentsApi'
import { useUpsertManualMatch } from '../hooks/useTournaments'
import type {
  FixtureWarningItem,
  TournamentDetailResponse,
  TournamentMatchResponse,
  TournamentTeamResponse,
} from '../types'

interface ManualMatchSheetProps {
  isOpen: boolean
  tournament: TournamentDetailResponse
  teams: TournamentTeamResponse[]
  defaultStageId: string
  defaultRoundNumber: number
  editingMatch: TournamentMatchResponse | null
  onClose: () => void
}

const ManualMatchForm: React.FC<Omit<ManualMatchSheetProps, 'isOpen'>> = ({
  tournament,
  teams,
  defaultStageId,
  defaultRoundNumber,
  editingMatch,
  onClose,
}) => {
  const activeTeams = teams.filter((t) => t.status === 'active')
  const [stageId, setStageId] = useState(editingMatch?.stageId ?? defaultStageId)
  const [groupId, setGroupId] = useState(editingMatch?.groupId ?? '')
  const [roundNumber, setRoundNumber] = useState(editingMatch?.roundNumber ?? defaultRoundNumber)
  const [roundLabel, setRoundLabel] = useState(
    editingMatch?.roundLabel ?? `Fecha ${defaultRoundNumber}`
  )
  const [legNumber, setLegNumber] = useState(editingMatch?.legNumber ?? 1)
  const [homeTeamId, setHomeTeamId] = useState(editingMatch?.homeTeamId ?? activeTeams[0]?.id ?? '')
  const [awayTeamId, setAwayTeamId] = useState(editingMatch?.awayTeamId ?? activeTeams[1]?.id ?? '')
  const [warnings, setWarnings] = useState<FixtureWarningItem[]>([])
  const [errorMessage, setErrorMessage] = useState<string | null>(null)

  const upsertMutation = useUpsertManualMatch(tournament.id)
  const selectedStage = tournament.stages.find((s) => s.id === stageId)
  const stageGroups = tournament.groups.filter((g) => g.stageId === stageId)
  const filteredTeams = groupId
    ? activeTeams.filter((t) => t.groupId === groupId)
    : activeTeams

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    setErrorMessage(null)
    if (!homeTeamId || !awayTeamId || homeTeamId === awayTeamId) {
      setErrorMessage('Seleccioná dos equipos distintos para el cruce.')
      return
    }

    try {
      const response = await upsertMutation.mutateAsync({
        matchId: editingMatch?.id ?? null,
        stageId,
        groupId: groupId || null,
        roundNumber,
        roundLabel: roundLabel.trim() || `Fecha ${roundNumber}`,
        homeTeamId,
        awayTeamId,
        legNumber,
      })

      if (response.warnings.length > 0) {
        setWarnings(response.warnings)
        toast.warning(
          `Cruce guardado con ${response.warnings.length} advertencia(s): ${response.warnings[0].message}`
        )
      } else {
        toast.success(editingMatch ? 'Cruce actualizado.' : 'Cruce manual agregado al fixture.')
      }
      onClose()
    } catch (error) {
      setErrorMessage(extractTournamentError(error, 'No se pudo guardar el cruce.').message)
    }
  }

  return (
    <form onSubmit={handleSubmit} className="flex flex-col h-full">
      <SheetHeader onClose={onClose}>
        <div className="flex items-center gap-3">
          <div className="h-10 w-10 rounded-xl bg-[#22242B] border border-[#31343E] flex items-center justify-center text-[#258653]">
            <Shuffle className="h-5 w-5" strokeWidth={1.75} />
          </div>
          <div>
            <h2 className="text-lg font-headline font-bold text-[#F2F3F5]">
              {editingMatch ? 'Editar Cruce Manual' : 'Agregar Cruce Manual'}
            </h2>
            <p className="text-xs text-[#9497A1]">
              Los cruces repetidos o dobles fechas emiten aviso sin bloquear el guardado.
            </p>
          </div>
        </div>
      </SheetHeader>

      <SheetBody className="space-y-4">
        {errorMessage && (
          <div className="p-3.5 rounded-xl bg-red-950/30 border border-red-500/40 text-xs text-red-300">
            {errorMessage}
          </div>
        )}

        {warnings.length > 0 && (
          <div className="p-3.5 rounded-xl bg-amber-950/30 border border-amber-600/40 text-xs text-amber-200 space-y-1">
            {warnings.map((w) => (
              <div key={w.code} className="flex items-center gap-2">
                <AlertTriangle className="h-4 w-4 shrink-0" />
                <span>{w.message}</span>
              </div>
            ))}
          </div>
        )}

        <div>
          <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Fase</label>
          <select
            value={stageId}
            onChange={(e) => {
              setStageId(e.target.value)
              setGroupId('')
            }}
            className="w-full text-base sm:text-sm rounded-xl border border-[#31343E] bg-[#22242B] px-3 py-2.5 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
          >
            {tournament.stages.map((s) => (
              <option key={s.id} value={s.id}>
                {s.name}
              </option>
            ))}
          </select>
        </div>

        {selectedStage?.stageType === 'groups' && stageGroups.length > 0 && (
          <div>
            <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Zona</label>
            <select
              value={groupId}
              onChange={(e) => setGroupId(e.target.value)}
              className="w-full text-base sm:text-sm rounded-xl border border-[#31343E] bg-[#22242B] px-3 py-2.5 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
            >
              <option value="">Interzonal / Todas</option>
              {stageGroups.map((g) => (
                <option key={g.id} value={g.id}>
                  {g.name}
                </option>
              ))}
            </select>
          </div>
        )}

        <div className="grid grid-cols-3 gap-3">
          <div>
            <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">N° Fecha</label>
            <input
              type="number"
              min={1}
              required
              value={roundNumber}
              onChange={(e) => {
                const next = Math.max(1, Number(e.target.value) || 1)
                setRoundNumber(next)
                setRoundLabel(`Fecha ${next}`)
              }}
              className="w-full text-base sm:text-sm font-mono rounded-xl border border-[#31343E] bg-[#22242B] px-3 py-2.5 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
            />
          </div>
          <div>
            <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Etiqueta</label>
            <input
              type="text"
              value={roundLabel}
              onChange={(e) => setRoundLabel(e.target.value)}
              className="w-full text-base sm:text-sm rounded-xl border border-[#31343E] bg-[#22242B] px-3 py-2.5 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
            />
          </div>
          <div>
            <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Vuelta</label>
            <select
              value={legNumber}
              onChange={(e) => setLegNumber(Number(e.target.value))}
              className="w-full text-base sm:text-sm rounded-xl border border-[#31343E] bg-[#22242B] px-3 py-2.5 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
            >
              <option value={1}>Ida</option>
              <option value={2}>Vuelta</option>
            </select>
          </div>
        </div>

        <div>
          <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Equipo Local *</label>
          <select
            required
            value={homeTeamId}
            onChange={(e) => setHomeTeamId(e.target.value)}
            className="w-full text-base sm:text-sm rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
          >
            <option value="">Seleccionar...</option>
            {(filteredTeams.length >= 2 ? filteredTeams : activeTeams).map((t) => (
              <option key={t.id} value={t.id}>
                {t.name}
              </option>
            ))}
          </select>
        </div>

        <div>
          <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Equipo Visitante *</label>
          <select
            required
            value={awayTeamId}
            onChange={(e) => setAwayTeamId(e.target.value)}
            className="w-full text-base sm:text-sm rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
          >
            <option value="">Seleccionar...</option>
            {(filteredTeams.length >= 2 ? filteredTeams : activeTeams).map((t) => (
              <option key={t.id} value={t.id}>
                {t.name}
              </option>
            ))}
          </select>
        </div>
      </SheetBody>

      <SheetFooter>
        <button
          type="button"
          onClick={onClose}
          className="min-h-[44px] px-4 rounded-xl border border-[#31343E] bg-[#22242B] text-xs font-bold text-[#9497A1] hover:text-white cursor-pointer"
        >
          Cancelar
        </button>
        <button
          type="submit"
          disabled={upsertMutation.isPending}
          className="min-h-[44px] px-5 rounded-xl bg-[#258653] hover:bg-[#1E6E44] text-white text-xs font-bold disabled:opacity-50 cursor-pointer"
        >
          {upsertMutation.isPending ? 'Guardando...' : 'Guardar cruce'}
        </button>
      </SheetFooter>
    </form>
  )
}

export const ManualMatchSheet: React.FC<ManualMatchSheetProps> = ({
  isOpen,
  tournament,
  teams,
  defaultStageId,
  defaultRoundNumber,
  editingMatch,
  onClose,
}) => (
  <Sheet isOpen={isOpen} onClose={onClose} side="right">
    {isOpen && (
      <ManualMatchForm
        key={`${editingMatch?.id ?? 'new'}-${defaultStageId}-${defaultRoundNumber}`}
        tournament={tournament}
        teams={teams}
        defaultStageId={defaultStageId}
        defaultRoundNumber={defaultRoundNumber}
        editingMatch={editingMatch}
        onClose={onClose}
      />
    )}
  </Sheet>
)
