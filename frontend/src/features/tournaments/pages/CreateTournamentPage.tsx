import React, { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { ArrowLeft, ArrowRight, Check } from 'lucide-react'
import { toast } from 'sonner'
import { NumericInput } from '@/components/ui/numeric-input'
import { Skeleton } from '@/components/ui/skeleton'
import { useSports } from '@/features/courts'
import { cn } from '@/lib/utils'
import { extractTournamentError } from '../api/tournamentsApi'
import { useCreateTournament } from '../hooks/useTournaments'
import type {
  FixtureMode,
  PlayoffAdvantageMode,
  TournamentFormat,
} from '../types'
import {
  DURATION_OPTIONS,
  FORMAT_LABELS,
  getTodayComplexDate,
  isSetsSportName,
} from '../utils/tournamentLabels'

const STEPS = ['Identidad', 'Formato', 'Reglas', 'Cupos y tarifas'] as const

const FORMAT_DESCRIPTIONS: Record<TournamentFormat, string> = {
  league: 'Todos contra todos en una única tabla general.',
  knockout: 'Llaves de eliminación directa con BYEs automáticos.',
  league_playoffs: 'Tabla única seguida de llaves entre los mejores clasificados.',
  groups_playoffs: 'Múltiples zonas con clasificación directa y mejores terceros opcionales.',
}

export const CreateTournamentPage: React.FC = () => {
  const navigate = useNavigate()
  const { data: sports = [], isLoading: loadingSports } = useSports()
  const createMutation = useCreateTournament()

  const [step, setStep] = useState(0)
  const [name, setName] = useState('')
  const [sportId, setSportId] = useState('')
  const [description, setDescription] = useState('')
  const [startDate, setStartDate] = useState(getTodayComplexDate())
  const [endDate, setEndDate] = useState('')
  const [matchDurationMinutes, setMatchDurationMinutes] = useState(60)

  const [format, setFormat] = useState<TournamentFormat>('league')
  const [fixtureMode, setFixtureMode] = useState<FixtureMode>('random')
  const [isHomeAndAway, setIsHomeAndAway] = useState(false)
  const [hasThirdPlaceMatch, setHasThirdPlaceMatch] = useState(false)
  const [groupCount, setGroupCount] = useState(2)
  const [qualifiersPerGroup, setQualifiersPerGroup] = useState(2)
  const [bestThirdPlacesCount, setBestThirdPlacesCount] = useState(0)
  const [playoffQualifiersCount, setPlayoffQualifiersCount] = useState(4)
  const [playoffHomeAndAway, setPlayoffHomeAndAway] = useState(false)
  const [playoffAdvantageMode, setPlayoffAdvantageMode] = useState<PlayoffAdvantageMode>('penalties')

  const [pointsWin, setPointsWin] = useState(3)
  const [pointsDraw, setPointsDraw] = useState(1)
  const [pointsLoss, setPointsLoss] = useState(0)
  const [setsToWin, setSetsToWin] = useState(2)
  const [yellowCardsForSuspension, setYellowCardsForSuspension] = useState(3)
  const [resetYellowCardsOnPlayoffs, setResetYellowCardsOnPlayoffs] = useState(false)

  const [minPlayersPerTeam, setMinPlayersPerTeam] = useState(5)
  const [maxPlayersPerTeam, setMaxPlayersPerTeam] = useState(12)
  const [registrationFeePerTeam, setRegistrationFeePerTeam] = useState(0)
  const [matchFeePerTeam, setMatchFeePerTeam] = useState(0)

  const [errorMessage, setErrorMessage] = useState<string | null>(null)

  const effectiveSportId = sportId || sports[0]?.id || ''
  const selectedSport = sports.find((s) => s.id === effectiveSportId)
  const isSetsSport = selectedSport ? isSetsSportName(selectedSport.name) : false

  const handleSelectSport = (nextId: string) => {
    setSportId(nextId)
    const found = sports.find((s) => s.id === nextId)
    if (!found) return
    if (isSetsSportName(found.name)) {
      setPointsWin(2)
      setPointsDraw(0)
      setPointsLoss(0)
      setMinPlayersPerTeam(found.name.toLowerCase().includes('voley') ? 6 : 1)
      setMaxPlayersPerTeam(found.name.toLowerCase().includes('voley') ? 14 : 2)
    } else {
      setPointsWin(3)
      setPointsDraw(1)
      setPointsLoss(0)
      const perSide = Math.max(1, Math.floor(found.maxPlayers / 2))
      setMinPlayersPerTeam(perSide)
      setMaxPlayersPerTeam(Math.min(50, perSide + 7))
    }
  }

  const handleNext = () => {
    setErrorMessage(null)
    if (step === 0) {
      if (!name.trim()) {
        setErrorMessage('Ingresá el nombre del torneo.')
        return
      }
      if (!effectiveSportId) {
        setErrorMessage('Seleccioná una disciplina deportiva.')
        return
      }
      if (endDate && endDate < startDate) {
        setErrorMessage('La fecha de finalización no puede ser anterior al inicio.')
        return
      }
    }
    setStep((prev) => Math.min(STEPS.length - 1, prev + 1))
  }

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    if (step < STEPS.length - 1) {
      handleNext()
      return
    }
    setErrorMessage(null)

    if (maxPlayersPerTeam < minPlayersPerTeam) {
      setErrorMessage('El máximo de jugadores debe ser mayor o igual al mínimo.')
      return
    }

    try {
      const created = await createMutation.mutateAsync({
        sportId: effectiveSportId,
        name: name.trim(),
        description: description.trim() || null,
        format,
        startDate,
        endDate: endDate || null,
        matchDurationMinutes,
        isHomeAndAway,
        hasThirdPlaceMatch,
        groupCount: format === 'groups_playoffs' ? groupCount : null,
        qualifiersPerGroup: format === 'groups_playoffs' ? qualifiersPerGroup : null,
        bestThirdPlacesCount: format === 'groups_playoffs' ? bestThirdPlacesCount : 0,
        playoffQualifiersCount: format === 'league_playoffs' ? playoffQualifiersCount : null,
        playoffHomeAndAway,
        playoffAdvantageMode,
        minPlayersPerTeam,
        maxPlayersPerTeam,
        pointsWin,
        pointsDraw: isSetsSport ? 0 : pointsDraw,
        pointsLoss,
        setsToWin: isSetsSport ? setsToWin : null,
        yellowCardsForSuspension,
        resetYellowCardsOnPlayoffs,
        registrationFeePerTeam,
        matchFeePerTeam,
        fixtureMode,
      })
      toast.success('Torneo creado. Ahora podés inscribir los equipos y sus listas de buena fe.')
      navigate(`/admin/tournaments/${created.id}?tab=teams`)
    } catch (error) {
      setErrorMessage(extractTournamentError(error, 'No se pudo crear el torneo.').message)
    }
  }

  const hasPlayoffs = format !== 'league'

  return (
    <div className="max-w-4xl mx-auto space-y-6 pb-16">
      <div className="flex items-center gap-3">
        <button
          type="button"
          onClick={() => navigate('/admin/tournaments')}
          className="min-h-[44px] min-w-[44px] rounded-xl border border-[#31343E] bg-[#16181D] flex items-center justify-center text-[#9497A1] hover:text-white cursor-pointer"
          aria-label="Volver a torneos"
        >
          <ArrowLeft className="h-5 w-5" />
        </button>
        <h1 className="text-2xl font-headline font-black text-[#F2F3F5]">Crear Torneo</h1>
      </div>

      {/* Navegación por pasos */}
      <nav aria-label="Pasos de configuración" className="grid grid-cols-2 sm:grid-cols-4 gap-2">
        {STEPS.map((label, idx) => (
          <button
            key={label}
            type="button"
            onClick={() => idx < step && setStep(idx)}
            className={cn(
              'min-h-[44px] px-3 rounded-xl border text-xs font-bold transition-colors text-center',
              idx === step
                ? 'border-[#258653] bg-[#258653] text-white'
                : idx < step
                  ? 'border-[#258653]/50 bg-[#164734]/40 text-[#A7B9A5] cursor-pointer'
                  : 'border-[#31343E] bg-[#16181D] text-[#9497A1] cursor-default'
            )}
          >
            {label}
          </button>
        ))}
      </nav>

      <form onSubmit={handleSubmit} className="rounded-2xl border border-[#31343E] bg-[#16181D] p-6 sm:p-8 space-y-6">
        {errorMessage && (
          <div className="p-3.5 rounded-xl bg-red-950/30 border border-red-500/40 text-xs text-red-300 font-medium">
            {errorMessage}
          </div>
        )}

        {step === 0 && (
          <div className="space-y-4">
            <div>
              <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Nombre del torneo *</label>
              <input
                type="text"
                required
                maxLength={150}
                value={name}
                onChange={(e) => setName(e.target.value)}
                placeholder="Ej: Liga Nocturna Apertura"
                className="w-full text-base sm:text-sm rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
              />
            </div>

            <div>
              <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Deporte *</label>
              {loadingSports ? (
                <Skeleton className="h-12 w-full rounded-xl bg-[#22242B]" />
              ) : (
                <div className="grid grid-cols-2 sm:grid-cols-5 gap-2">
                  {sports.map((s) => (
                    <button
                      key={s.id}
                      type="button"
                      onClick={() => handleSelectSport(s.id)}
                      className={cn(
                        'min-h-[44px] px-3 py-2 rounded-xl border text-xs font-bold transition-colors cursor-pointer',
                        effectiveSportId === s.id
                          ? 'border-[#258653] bg-[#258653]/20 text-white'
                          : 'border-[#31343E] bg-[#22242B] text-[#9497A1] hover:text-white'
                      )}
                    >
                      {s.name}
                    </button>
                  ))}
                </div>
              )}
              {selectedSport && (
                <p className="text-xs text-[#A7B9A5] mt-2">
                  Sistema de marcador detectado:{' '}
                  <strong>{isSetsSport ? 'Sets y games (sin empates)' : 'Goles / puntos'}</strong>.
                </p>
              )}
            </div>

            <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
              <div>
                <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Fecha de inicio *</label>
                <input
                  type="date"
                  required
                  value={startDate}
                  onChange={(e) => setStartDate(e.target.value)}
                  className="w-full text-base sm:text-sm font-mono rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
                />
              </div>
              <div>
                <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Fecha fin estimada</label>
                <input
                  type="date"
                  min={startDate}
                  value={endDate}
                  onChange={(e) => setEndDate(e.target.value)}
                  className="w-full text-base sm:text-sm font-mono rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
                />
              </div>
              <div>
                <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Duración de partido</label>
                <select
                  value={matchDurationMinutes}
                  onChange={(e) => setMatchDurationMinutes(Number(e.target.value))}
                  className="w-full text-base sm:text-sm font-mono rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
                >
                  {DURATION_OPTIONS.map((m) => (
                    <option key={m} value={m}>
                      {m} min
                    </option>
                  ))}
                </select>
              </div>
            </div>

            <div>
              <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Descripción / Reglamento breve</label>
              <textarea
                rows={3}
                value={description}
                onChange={(e) => setDescription(e.target.value)}
                placeholder="Categoría, días habituales de juego o premios."
                className="w-full text-base sm:text-sm rounded-xl border border-[#31343E] bg-[#22242B] p-3 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
              />
            </div>
          </div>
        )}

        {step === 1 && (
          <div className="space-y-5">
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              {(Object.keys(FORMAT_LABELS) as TournamentFormat[]).map((key) => (
                <button
                  key={key}
                  type="button"
                  onClick={() => setFormat(key)}
                  className={cn(
                    'p-4 rounded-xl border text-left space-y-1 transition-colors cursor-pointer',
                    format === key
                      ? 'border-[#258653] bg-[#258653]/15 text-white'
                      : 'border-[#31343E] bg-[#22242B] text-[#9497A1] hover:text-white'
                  )}
                >
                  <p className="text-sm font-bold text-[#F2F3F5]">{FORMAT_LABELS[key]}</p>
                  <p className="text-xs text-[#9497A1]">{FORMAT_DESCRIPTIONS[key]}</p>
                </button>
              ))}
            </div>

            {format === 'groups_playoffs' && (
              <div className="grid grid-cols-1 sm:grid-cols-3 gap-3 p-4 rounded-xl bg-[#22242B] border border-[#31343E]">
                <div>
                  <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Cantidad de zonas</label>
                  <input
                    type="number"
                    min={2}
                    max={16}
                    value={groupCount}
                    onChange={(e) => setGroupCount(Math.max(2, Number(e.target.value) || 2))}
                    className="w-full text-base sm:text-sm font-mono rounded-lg border border-[#31343E] bg-[#17181C] px-3 py-2 text-[#F2F3F5]"
                  />
                </div>
                <div>
                  <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Clasifican por zona</label>
                  <input
                    type="number"
                    min={1}
                    max={8}
                    value={qualifiersPerGroup}
                    onChange={(e) => setQualifiersPerGroup(Math.max(1, Number(e.target.value) || 1))}
                    className="w-full text-base sm:text-sm font-mono rounded-lg border border-[#31343E] bg-[#17181C] px-3 py-2 text-[#F2F3F5]"
                  />
                </div>
                <div>
                  <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Mejores terceros</label>
                  <input
                    type="number"
                    min={0}
                    max={8}
                    value={bestThirdPlacesCount}
                    onChange={(e) => setBestThirdPlacesCount(Math.max(0, Number(e.target.value) || 0))}
                    className="w-full text-base sm:text-sm font-mono rounded-lg border border-[#31343E] bg-[#17181C] px-3 py-2 text-[#F2F3F5]"
                  />
                </div>
              </div>
            )}

            {format === 'league_playoffs' && (
              <div className="p-4 rounded-xl bg-[#22242B] border border-[#31343E] max-w-xs">
                <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">
                  Equipos que clasifican a Playoffs
                </label>
                <input
                  type="number"
                  min={2}
                  max={32}
                  value={playoffQualifiersCount}
                  onChange={(e) => setPlayoffQualifiersCount(Math.max(2, Number(e.target.value) || 2))}
                  className="w-full text-base sm:text-sm font-mono rounded-lg border border-[#31343E] bg-[#17181C] px-3 py-2 text-[#F2F3F5]"
                />
              </div>
            )}

            <div className="space-y-2.5">
              {format !== 'knockout' && (
                <label className="flex items-center gap-2.5 text-sm text-[#F2F3F5] cursor-pointer">
                  <input
                    type="checkbox"
                    checked={isHomeAndAway}
                    onChange={(e) => setIsHomeAndAway(e.target.checked)}
                    className="h-4 w-4 accent-[#258653]"
                  />
                  <span>Fase regular ida y vuelta (2 ruedas)</span>
                </label>
              )}

              {hasPlayoffs && (
                <>
                  <label className="flex items-center gap-2.5 text-sm text-[#F2F3F5] cursor-pointer">
                    <input
                      type="checkbox"
                      checked={playoffHomeAndAway}
                      onChange={(e) => setPlayoffHomeAndAway(e.target.checked)}
                      className="h-4 w-4 accent-[#258653]"
                    />
                    <span>Llaves eliminatorias ida y vuelta (global sin gol de visitante)</span>
                  </label>
                  <label className="flex items-center gap-2.5 text-sm text-[#F2F3F5] cursor-pointer">
                    <input
                      type="checkbox"
                      checked={hasThirdPlaceMatch}
                      onChange={(e) => setHasThirdPlaceMatch(e.target.checked)}
                      className="h-4 w-4 accent-[#258653]"
                    />
                    <span>Incluir partido por tercer puesto</span>
                  </label>
                </>
              )}
            </div>

            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3 pt-2">
              <div>
                <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Modo preferido de fixture</label>
                <select
                  value={fixtureMode}
                  onChange={(e) => setFixtureMode(e.target.value as FixtureMode)}
                  className="w-full text-base sm:text-sm rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5]"
                >
                  <option value="random">Sorteo aleatorio balanceado</option>
                  <option value="manual">Asignación manual por fecha</option>
                </select>
              </div>
              {hasPlayoffs && (
                <div>
                  <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Empate en Playoffs</label>
                  <select
                    value={playoffAdvantageMode}
                    onChange={(e) => setPlayoffAdvantageMode(e.target.value as PlayoffAdvantageMode)}
                    className="w-full text-base sm:text-sm rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5]"
                  >
                    <option value="penalties">Definición por penales</option>
                    <option value="higher_seed_advantage">Ventaja deportiva al mejor clasificado</option>
                  </select>
                </div>
              )}
            </div>
          </div>
        )}

        {step === 2 && (
          <div className="space-y-5">
            <div className="grid grid-cols-3 gap-3">
              <div>
                <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Puntos victoria</label>
                <input
                  type="number"
                  value={pointsWin}
                  onChange={(e) => setPointsWin(Number(e.target.value) || 0)}
                  className="w-full text-base sm:text-sm font-mono rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5]"
                />
              </div>
              {!isSetsSport && (
                <div>
                  <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Puntos empate</label>
                  <input
                    type="number"
                    value={pointsDraw}
                    onChange={(e) => setPointsDraw(Number(e.target.value) || 0)}
                    className="w-full text-base sm:text-sm font-mono rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5]"
                  />
                </div>
              )}
              <div>
                <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Puntos derrota</label>
                <input
                  type="number"
                  value={pointsLoss}
                  onChange={(e) => setPointsLoss(Number(e.target.value) || 0)}
                  className="w-full text-base sm:text-sm font-mono rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5]"
                />
              </div>
              {isSetsSport && (
                <div>
                  <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Sets para ganar</label>
                  <select
                    value={setsToWin}
                    onChange={(e) => setSetsToWin(Number(e.target.value))}
                    className="w-full text-base sm:text-sm font-mono rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5]"
                  >
                    <option value={1}>1 set</option>
                    <option value={2}>2 sets (mejor de 3)</option>
                    <option value={3}>3 sets (mejor de 5)</option>
                  </select>
                </div>
              )}
            </div>

            <div className="p-4 rounded-xl bg-[#22242B] border border-[#31343E] space-y-3">
              <div className="max-w-sm">
                <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">
                  Amarillas acumuladas para 1 fecha de suspensión (0 desactiva)
                </label>
                <input
                  type="number"
                  min={0}
                  max={20}
                  value={yellowCardsForSuspension}
                  onChange={(e) => setYellowCardsForSuspension(Math.max(0, Number(e.target.value) || 0))}
                  className="w-full text-base sm:text-sm font-mono rounded-lg border border-[#31343E] bg-[#17181C] px-3 py-2 text-[#F2F3F5]"
                />
              </div>
              {hasPlayoffs && (
                <label className="flex items-center gap-2.5 text-sm text-[#F2F3F5] cursor-pointer">
                  <input
                    type="checkbox"
                    checked={resetYellowCardsOnPlayoffs}
                    onChange={(e) => setResetYellowCardsOnPlayoffs(e.target.checked)}
                    className="h-4 w-4 accent-[#258653]"
                  />
                  <span>Limpiar amarillas acumuladas al pasar a Playoffs</span>
                </label>
              )}
              <p className="text-xs text-[#9497A1]">
                La tarjeta roja directa genera 1 fecha automática (ajustable luego en Tribunal / Suspensiones).
              </p>
            </div>
          </div>
        )}

        {step === 3 && (
          <div className="space-y-5">
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
              <div>
                <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">
                  Mínimo de jugadores por equipo
                </label>
                <input
                  type="number"
                  min={1}
                  max={50}
                  value={minPlayersPerTeam}
                  onChange={(e) => setMinPlayersPerTeam(Math.max(1, Number(e.target.value) || 1))}
                  className="w-full text-base sm:text-sm font-mono rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5]"
                />
              </div>
              <div>
                <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">
                  Máximo de jugadores por equipo
                </label>
                <input
                  type="number"
                  min={minPlayersPerTeam}
                  max={50}
                  value={maxPlayersPerTeam}
                  onChange={(e) => setMaxPlayersPerTeam(Math.max(1, Number(e.target.value) || 1))}
                  className="w-full text-base sm:text-sm font-mono rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5]"
                />
              </div>
            </div>

            <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
              <div>
                <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">
                  Inscripción por equipo (ARS)
                </label>
                <NumericInput
                  min={0}
                  allowZero
                  value={registrationFeePerTeam}
                  onChange={(val) => setRegistrationFeePerTeam(Math.max(0, val))}
                  className="w-full text-base sm:text-sm font-mono font-bold rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5]"
                />
              </div>
              <div>
                <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">
                  Valor de cancha por partido y por equipo (ARS)
                </label>
                <NumericInput
                  min={0}
                  allowZero
                  value={matchFeePerTeam}
                  onChange={(val) => setMatchFeePerTeam(Math.max(0, val))}
                  className="w-full text-base sm:text-sm font-mono font-bold rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5]"
                />
                <p className="text-xs text-[#9497A1] mt-1">
                  Total reflejado por partido en agenda: ${(matchFeePerTeam * 2).toLocaleString('es-AR')}.
                </p>
              </div>
            </div>
          </div>
        )}

        <div className="flex items-center justify-between pt-5 border-t border-[#31343E]">
          <button
            type="button"
            onClick={() => (step === 0 ? navigate('/admin/tournaments') : setStep((prev) => prev - 1))}
            className="min-h-[44px] px-4 rounded-xl border border-[#31343E] bg-[#22242B] text-xs font-bold text-[#9497A1] hover:text-white cursor-pointer"
          >
            {step === 0 ? 'Cancelar' : 'Anterior'}
          </button>

          {step < STEPS.length - 1 ? (
            <button
              key="wizard-next"
              type="button"
              onClick={handleNext}
              className="min-h-[44px] px-5 rounded-xl bg-[#258653] hover:bg-[#1E6E44] text-white text-xs font-bold inline-flex items-center gap-1.5 cursor-pointer"
            >
              <span>Siguiente</span>
              <ArrowRight className="h-4 w-4" />
            </button>
          ) : (
            <button
              key="wizard-submit"
              type="submit"
              disabled={createMutation.isPending}
              className="min-h-[44px] px-6 rounded-xl bg-[#258653] hover:bg-[#1E6E44] text-white text-xs font-bold inline-flex items-center gap-1.5 disabled:opacity-50 cursor-pointer"
            >
              <Check className="h-4 w-4" strokeWidth={2} />
              <span>{createMutation.isPending ? 'Creando...' : 'Crear Torneo'}</span>
            </button>
          )}
        </div>
      </form>
    </div>
  )
}
