import React, { useMemo } from 'react'
import { Trophy } from 'lucide-react'
import { Skeleton } from '@/components/ui/skeleton'
import { cn } from '@/lib/utils'
import type {
  TournamentDetailResponse,
  TournamentFixtureResponse,
  TournamentMatchResponse,
  TournamentStandingsResponse,
} from '../types'
import { formatShortDate, utcIsoToComplexLocalParts } from '../utils/tournamentLabels'

interface StandingsAndBracketTabProps {
  tournament: TournamentDetailResponse
  standings: TournamentStandingsResponse | undefined
  fixture: TournamentFixtureResponse | undefined
  isLoading: boolean
  onSelectBracketMatch: (match: TournamentMatchResponse) => void
}

export const StandingsAndBracketTab: React.FC<StandingsAndBracketTabProps> = ({
  tournament,
  standings,
  fixture,
  isLoading,
  onSelectBracketMatch,
}) => {
  const isSetsMode = tournament.scoringMode === 'sets_games'

  const knockoutStage = fixture?.stages.find((s) => s.stageType === 'knockout')
  const bracketRounds = useMemo(() => {
    if (!knockoutStage || !fixture) return []
    const koMatches = fixture.matches.filter((m) => m.stageId === knockoutStage.id)
    const grouped = new Map<number, TournamentMatchResponse[]>()
    for (const m of koMatches) {
      const list = grouped.get(m.roundNumber) ?? []
      list.push(m)
      grouped.set(m.roundNumber, list)
    }
    return Array.from(grouped.entries()).sort((a, b) => a[0] - b[0])
  }, [knockoutStage, fixture])

  const qualifyCutoff =
    tournament.format === 'league_playoffs'
      ? (tournament.playoffQualifiersCount ?? 0)
      : tournament.format === 'groups_playoffs'
        ? (tournament.qualifiersPerGroup ?? 0)
        : 0

  if (isLoading) {
    return (
      <div className="space-y-4">
        <Skeleton className="h-56 rounded-2xl bg-[#22242B]" />
        <Skeleton className="h-56 rounded-2xl bg-[#22242B]" />
      </div>
    )
  }

  const tables = standings?.tables ?? []

  return (
    <div className="space-y-6">
      {tables.length > 0 && (
        <div className="space-y-5">
          {tables.map((table) => (
            <section
              key={table.groupId ?? 'general'}
              className="rounded-2xl border border-[#31343E] bg-[#16181D] overflow-hidden"
            >
              <div className="px-5 py-3.5 bg-[#111215] border-b border-[#31343E] flex items-center justify-between">
                <h3 className="text-sm font-headline font-bold text-[#F2F3F5]">{table.groupName}</h3>
                {qualifyCutoff > 0 && (
                  <span className="text-xs text-[#A7B9A5]">Clasifican los primeros {qualifyCutoff}</span>
                )}
              </div>

              <div className="overflow-x-auto">
                <table className="w-full text-xs text-left min-w-[600px]">
                  <thead>
                    <tr className="text-[#9497A1] border-b border-[#31343E] bg-[#17181C]">
                      <th className="py-2.5 pl-5 pr-2 w-10">#</th>
                      <th className="py-2.5 px-2">Equipo</th>
                      <th className="py-2.5 px-2 text-center font-bold text-[#F2F3F5]">PTS</th>
                      <th className="py-2.5 px-2 text-center">PJ</th>
                      <th className="py-2.5 px-2 text-center">PG</th>
                      {!isSetsMode && <th className="py-2.5 px-2 text-center">PE</th>}
                      <th className="py-2.5 px-2 text-center">PP</th>
                      {isSetsMode ? (
                        <>
                          <th className="py-2.5 px-2 text-center">SF</th>
                          <th className="py-2.5 px-2 text-center">SC</th>
                          <th className="py-2.5 px-2 text-center">DS</th>
                          <th className="py-2.5 px-2 text-center">DG</th>
                        </>
                      ) : (
                        <>
                          <th className="py-2.5 px-2 text-center">GF</th>
                          <th className="py-2.5 px-2 text-center">GC</th>
                          <th className="py-2.5 px-2 text-center">DG</th>
                        </>
                      )}
                      <th className="py-2.5 pl-2 pr-5 text-center">TA / TR</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-[#31343E]/50">
                    {table.rows.map((row) => {
                      const isQualified = qualifyCutoff > 0 && row.position <= qualifyCutoff && row.teamStatus === 'active'
                      return (
                        <tr
                          key={row.teamId}
                          className={cn(
                            'hover:bg-[#22242B]/60 transition-colors',
                            isQualified && 'bg-[#258653]/10'
                          )}
                        >
                          <td className="py-3 pl-5 pr-2 font-mono font-bold text-[#9497A1]">
                            <span
                              className={cn(
                                'inline-flex h-6 w-6 items-center justify-center rounded-md',
                                isQualified && 'bg-[#258653] text-white'
                              )}
                            >
                              {row.position}
                            </span>
                          </td>
                          <td className="py-3 px-2 font-bold text-[#F2F3F5]">
                            {row.teamName}
                            {row.teamStatus === 'withdrawn' && (
                              <span className="ml-2 text-[10px] font-semibold text-[#9497A1]">(Baja)</span>
                            )}
                          </td>
                          <td className="py-3 px-2 text-center font-mono font-black text-sm text-[#4ADE80]">
                            {row.points}
                          </td>
                          <td className="py-3 px-2 text-center font-mono text-[#F2F3F5]">{row.played}</td>
                          <td className="py-3 px-2 text-center font-mono text-[#F2F3F5]">{row.won}</td>
                          {!isSetsMode && (
                            <td className="py-3 px-2 text-center font-mono text-[#9497A1]">{row.drawn}</td>
                          )}
                          <td className="py-3 px-2 text-center font-mono text-[#9497A1]">{row.lost}</td>
                          {isSetsMode ? (
                            <>
                              <td className="py-3 px-2 text-center font-mono text-[#F2F3F5]">{row.setsFor}</td>
                              <td className="py-3 px-2 text-center font-mono text-[#9497A1]">{row.setsAgainst}</td>
                              <td className="py-3 px-2 text-center font-mono font-bold text-[#F2F3F5]">
                                {row.setsDifference > 0 ? `+${row.setsDifference}` : row.setsDifference}
                              </td>
                              <td className="py-3 px-2 text-center font-mono text-[#9497A1]">
                                {row.goalDifference > 0 ? `+${row.goalDifference}` : row.goalDifference}
                              </td>
                            </>
                          ) : (
                            <>
                              <td className="py-3 px-2 text-center font-mono text-[#F2F3F5]">{row.goalsFor}</td>
                              <td className="py-3 px-2 text-center font-mono text-[#9497A1]">{row.goalsAgainst}</td>
                              <td className="py-3 px-2 text-center font-mono font-bold text-[#F2F3F5]">
                                {row.goalDifference > 0 ? `+${row.goalDifference}` : row.goalDifference}
                              </td>
                            </>
                          )}
                          <td className="py-3 pl-2 pr-5 text-center font-mono text-[#9497A1]">
                            {row.yellowCards} / {row.redCards}
                          </td>
                        </tr>
                      )
                    })}
                  </tbody>
                </table>
              </div>
            </section>
          ))}
        </div>
      )}

      {bracketRounds.length > 0 && (
        <section className="rounded-2xl border border-[#31343E] bg-[#16181D] overflow-hidden">
          <div className="px-5 py-3.5 bg-[#111215] border-b border-[#31343E] flex items-center justify-between">
            <h3 className="text-sm font-headline font-bold text-[#F2F3F5] flex items-center gap-2">
              <Trophy className="h-4 w-4 text-[#258653]" />
              <span>Llaves de Eliminación Directa</span>
            </h3>
            <span className="text-xs text-[#9497A1]">Deslizá horizontalmente para recorrer rondas</span>
          </div>

          <div className="p-5 overflow-x-auto touch-pan-x">
            <div className="flex gap-6 min-w-max items-stretch">
              {bracketRounds.map(([roundNum, roundMatches]) => {
                const primaryLabel = roundMatches.find((m) => m.matchOrder === 1)?.roundLabel ?? `Ronda ${roundNum}`
                return (
                  <div key={roundNum} className="w-64 flex flex-col gap-3">
                    <h4 className="text-xs font-bold text-[#A7B9A5] text-center pb-1 border-b border-[#31343E]">
                      {primaryLabel}
                    </h4>
                    <div className="flex-1 flex flex-col justify-around gap-3">
                      {roundMatches.map((match) => {
                        const homeLabel = match.homeTeamName ?? match.homePlaceholder ?? 'A definir'
                        const awayLabel = match.isBye
                          ? 'LIBRE'
                          : (match.awayTeamName ?? match.awayPlaceholder ?? 'A definir')
                        const timeInfo = match.startTimeUtc
                          ? utcIsoToComplexLocalParts(match.startTimeUtc)
                          : null
                        const isFinished = match.status === 'completed' || match.status === 'walkover'
                        const interactive = !match.isBye && Boolean(match.homeTeamId && match.awayTeamId)

                        return (
                          <button
                            key={match.id}
                            type="button"
                            disabled={!interactive}
                            onClick={() => interactive && onSelectBracketMatch(match)}
                            className={cn(
                              'w-full text-left rounded-xl border bg-[#22242B] overflow-hidden transition-colors',
                              interactive
                                ? 'border-[#31343E] hover:border-[#258653] cursor-pointer'
                                : 'border-[#31343E]/60 opacity-80 cursor-default'
                            )}
                          >
                            {(match.roundLabel === 'Tercer Puesto' || match.legNumber === 2 || timeInfo) && (
                              <div className="px-3 py-1 bg-[#111215] border-b border-[#31343E]/70 flex items-center justify-between text-[10px] font-mono text-[#9497A1]">
                                <span>
                                  {match.roundLabel === 'Tercer Puesto'
                                    ? '3er Puesto'
                                    : knockoutStage?.isHomeAndAway && !match.isBye
                                      ? `Partido ${match.legNumber}`
                                      : ''}
                                </span>
                                {timeInfo && (
                                  <span>
                                    {formatShortDate(timeInfo.dateStr)} {timeInfo.timeStr}
                                  </span>
                                )}
                              </div>
                            )}
                            <div
                              className={cn(
                                'px-3 py-2 flex items-center justify-between gap-2 text-xs border-b border-[#31343E]/50',
                                match.winnerTeamId && match.winnerTeamId === match.homeTeamId
                                  ? 'bg-[#258653]/15 text-[#4ADE80] font-bold'
                                  : 'text-[#F2F3F5] font-medium'
                              )}
                            >
                              <span className="truncate">
                                {match.homeSeed ? `${match.homeSeed}. ` : ''}
                                {homeLabel}
                              </span>
                              <span className="font-mono font-bold shrink-0">
                                {isFinished && !match.isBye ? match.homeScore ?? 0 : '-'}
                                {match.homePenaltyScore !== null ? ` (${match.homePenaltyScore})` : ''}
                              </span>
                            </div>
                            <div
                              className={cn(
                                'px-3 py-2 flex items-center justify-between gap-2 text-xs',
                                match.winnerTeamId && match.winnerTeamId === match.awayTeamId
                                  ? 'bg-[#258653]/15 text-[#4ADE80] font-bold'
                                  : 'text-[#9497A1] font-medium'
                              )}
                            >
                              <span className="truncate">
                                {match.awaySeed ? `${match.awaySeed}. ` : ''}
                                {awayLabel}
                              </span>
                              <span className="font-mono font-bold shrink-0">
                                {isFinished && !match.isBye ? match.awayScore ?? 0 : '-'}
                                {match.awayPenaltyScore !== null ? ` (${match.awayPenaltyScore})` : ''}
                              </span>
                            </div>
                          </button>
                        )
                      })}
                    </div>
                  </div>
                )
              })}
            </div>
          </div>
        </section>
      )}

      {tables.length === 0 && bracketRounds.length === 0 && (
        <div className="rounded-2xl border border-[#31343E] bg-[#16181D] p-10 text-center text-sm text-[#9497A1]">
          Generá el fixture del torneo para visualizar tablas de posiciones o llaves eliminatorias.
        </div>
      )}
    </div>
  )
}
