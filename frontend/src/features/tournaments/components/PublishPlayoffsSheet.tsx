import React, { useState } from 'react'
import { ArrowDown, ArrowUp, Trophy } from 'lucide-react'
import { toast } from 'sonner'
import { Sheet, SheetBody, SheetFooter, SheetHeader } from '@/components/ui/sheet'
import { Skeleton } from '@/components/ui/skeleton'
import { extractTournamentError } from '../api/tournamentsApi'
import { useGeneratePlayoffs, usePlayoffSeedsPreview } from '../hooks/useTournaments'
import type { PlayoffPreviewSeedResponse } from '../types'

interface PublishPlayoffsSheetProps {
  isOpen: boolean
  tournamentId: string
  playoffStageId: string | null
  onClose: () => void
}

const PublishPlayoffsContent: React.FC<{
  tournamentId: string
  playoffStageId: string
  initialSeeds: PlayoffPreviewSeedResponse[]
  onClose: () => void
}> = ({ tournamentId, playoffStageId, initialSeeds, onClose }) => {
  const [ordered, setOrdered] = useState<PlayoffPreviewSeedResponse[]>(initialSeeds)
  const [errorMessage, setErrorMessage] = useState<string | null>(null)
  const generateMutation = useGeneratePlayoffs(tournamentId)

  const move = (index: number, delta: -1 | 1) => {
    const target = index + delta
    if (target < 0 || target >= ordered.length) return
    setOrdered((prev) => {
      const next = [...prev]
      const temp = next[index]
      next[index] = next[target]
      next[target] = temp
      return next.map((item, i) => ({ ...item, seed: i + 1 }))
    })
  }

  const handlePublish = async () => {
    setErrorMessage(null)
    try {
      await generateMutation.mutateAsync({
        stageId: playoffStageId,
        payload: {
          publish: true,
          customSeeds: ordered.map((item, idx) => ({ seed: idx + 1, teamId: item.teamId })),
        },
      })
      toast.success('Llaves de Playoffs publicadas correctamente.')
      onClose()
    } catch (error) {
      setErrorMessage(extractTournamentError(error, 'No se pudieron generar los Playoffs.').message)
    }
  }

  return (
    <div className="flex flex-col h-full">
      <SheetHeader onClose={onClose}>
        <div className="flex items-center gap-3">
          <div className="h-10 w-10 rounded-xl bg-[#22242B] border border-[#31343E] flex items-center justify-center text-[#258653]">
            <Trophy className="h-5 w-5" strokeWidth={1.75} />
          </div>
          <div>
            <h2 className="text-lg font-headline font-bold text-[#F2F3F5]">Pre-armar y Publicar Playoffs</h2>
            <p className="text-sm text-[#9497A1]">
              Podés reordenar el sembrado (1° vs último, 2° vs anteúltimo) antes de publicar.
            </p>
          </div>
        </div>
      </SheetHeader>

      <SheetBody className="space-y-3">
        {errorMessage && (
          <div className="p-3.5 rounded-xl bg-red-950/30 border border-red-500/40 text-sm text-red-300">
            {errorMessage}
          </div>
        )}

        {ordered.length < 2 ? (
          <p className="text-sm text-[#9497A1]">No hay suficientes equipos clasificados para armar llaves.</p>
        ) : (
          ordered.map((item, idx) => (
            <div
              key={item.teamId}
              className="p-3 rounded-xl bg-[#22242B] border border-[#31343E] flex items-center justify-between gap-3"
            >
              <div className="flex items-center gap-3 min-w-0">
                <span className="h-8 w-8 rounded-lg bg-[#164734] text-white font-mono text-sm font-bold flex items-center justify-center shrink-0">
                  #{idx + 1}
                </span>
                <div className="min-w-0">
                  <p className="text-sm font-bold text-[#F2F3F5] truncate">{item.teamName}</p>
                  <p className="text-sm text-[#9497A1]">{item.sourceLabel}</p>
                </div>
              </div>
              <div className="flex items-center gap-1 shrink-0">
                <button
                  type="button"
                  disabled={idx === 0}
                  onClick={() => move(idx, -1)}
                  className="h-9 w-9 rounded-lg border border-[#31343E] bg-[#17181C] flex items-center justify-center text-[#F2F3F5] disabled:opacity-30 cursor-pointer"
                  aria-label="Subir posición"
                >
                  <ArrowUp className="h-4 w-4" />
                </button>
                <button
                  type="button"
                  disabled={idx === ordered.length - 1}
                  onClick={() => move(idx, 1)}
                  className="h-9 w-9 rounded-lg border border-[#31343E] bg-[#17181C] flex items-center justify-center text-[#F2F3F5] disabled:opacity-30 cursor-pointer"
                  aria-label="Bajar posición"
                >
                  <ArrowDown className="h-4 w-4" />
                </button>
              </div>
            </div>
          ))
        )}
      </SheetBody>

      <SheetFooter>
        <button
          type="button"
          onClick={onClose}
          className="min-h-[44px] px-4 rounded-xl border border-[#31343E] bg-[#22242B] text-sm font-bold text-[#9497A1] hover:text-white cursor-pointer"
        >
          Cancelar
        </button>
        <button
          type="button"
          disabled={generateMutation.isPending || ordered.length < 2}
          onClick={handlePublish}
          className="min-h-[44px] px-5 rounded-xl bg-[#258653] hover:bg-[#1E6E44] text-white text-sm font-bold disabled:opacity-50 cursor-pointer"
        >
          {generateMutation.isPending ? 'Publicando...' : 'Publicar llaves'}
        </button>
      </SheetFooter>
    </div>
  )
}

export const PublishPlayoffsSheet: React.FC<PublishPlayoffsSheetProps> = ({
  isOpen,
  tournamentId,
  playoffStageId,
  onClose,
}) => {
  const { data: preview = [], isLoading } = usePlayoffSeedsPreview(
    tournamentId,
    playoffStageId ?? undefined,
    isOpen
  )

  return (
    <Sheet isOpen={isOpen} onClose={onClose} side="right">
      {isOpen && playoffStageId && (
        isLoading ? (
          <div className="p-6 space-y-3">
            <Skeleton className="h-12 w-full bg-[#22242B]" />
            <Skeleton className="h-12 w-full bg-[#22242B]" />
            <Skeleton className="h-12 w-full bg-[#22242B]" />
          </div>
        ) : (
          <PublishPlayoffsContent
            key={`${playoffStageId}-${preview.map((p) => p.teamId).join(',')}`}
            tournamentId={tournamentId}
            playoffStageId={playoffStageId}
            initialSeeds={preview}
            onClose={onClose}
          />
        )
      )}
    </Sheet>
  )
}
