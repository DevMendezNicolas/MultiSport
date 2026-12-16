import React, { useState } from 'react'
import { AlertTriangle, Dumbbell, ShieldAlert, Trash2, Users } from 'lucide-react'
import { toast } from 'sonner'
import {
  Sheet,
  SheetBody,
  SheetFooter,
  SheetHeader,
} from '@/components/ui/sheet'
import { extractSportApiError } from '../api/sportsApi'
import { useDeleteCustomSport } from '../hooks/useSportsCatalog'
import type { ComplexSportItemResponse } from '../types'

interface DeleteCustomSportSheetProps {
  sport: ComplexSportItemResponse | null
  isOpen: boolean
  onClose: () => void
}

function getActiveDependencyItems(sport: ComplexSportItemResponse): string[] {
  const items: string[] = []
  if (sport.activeCourtsCount > 0) {
    items.push(
      `${sport.activeCourtsCount} cancha${sport.activeCourtsCount === 1 ? '' : 's'} activa${sport.activeCourtsCount === 1 ? '' : 's'}`
    )
  }
  if (sport.activeTournamentsCount > 0) {
    items.push(
      `${sport.activeTournamentsCount} torneo${sport.activeTournamentsCount === 1 ? '' : 's'} en curso o borrador`
    )
  }
  if (sport.activeRecurringRulesCount > 0) {
    items.push(
      `${sport.activeRecurringRulesCount} regla${sport.activeRecurringRulesCount === 1 ? '' : 's'} de turno fijo activa${sport.activeRecurringRulesCount === 1 ? '' : 's'}`
    )
  }
  if (sport.futureBookingsCount > 0) {
    items.push(
      `${sport.futureBookingsCount} reserva${sport.futureBookingsCount === 1 ? '' : 's'} futura${sport.futureBookingsCount === 1 ? '' : 's'}`
    )
  }
  return items
}

export const DeleteCustomSportSheet: React.FC<DeleteCustomSportSheetProps> = ({
  sport,
  isOpen,
  onClose,
}) => {
  const deleteMutation = useDeleteCustomSport()
  const [conflictError, setConflictError] = useState<string | null>(null)

  if (!sport) return null

  const activeDependencies = getActiveDependencyItems(sport)
  const isBlockedByKnownUsage = activeDependencies.length > 0

  const handleConfirmDelete = async () => {
    if (deleteMutation.isPending || isBlockedByKnownUsage) return
    setConflictError(null)

    try {
      await deleteMutation.mutateAsync(sport.id)
      toast.success(`Deporte propio "${sport.name}" eliminado.`)
      onClose()
    } catch (error) {
      const message = extractSportApiError(error, 'No se pudo eliminar el deporte.')
      setConflictError(message)
      toast.error(message)
    }
  }

  return (
    <Sheet
      isOpen={isOpen}
      onClose={deleteMutation.isPending ? () => {} : onClose}
      side="right"
    >
      <div className="flex flex-col h-full bg-[#16181D] text-[#F2F3F5]">
        <SheetHeader onClose={deleteMutation.isPending ? () => {} : onClose}>
          <div className="flex items-center gap-3">
            <div className="h-10 w-10 rounded-xl bg-red-950/40 border border-red-900/50 flex items-center justify-center text-red-400 shrink-0">
              <Trash2 className="h-5 w-5" strokeWidth={2} />
            </div>
            <div>
              <h2 className="text-base sm:text-lg font-black text-[#F2F3F5] uppercase tracking-tight font-headline">
                Eliminar Deporte Propio
              </h2>
              <span className="text-sm text-[#9497A1] block">
                Baja lógica del catálogo personalizado
              </span>
            </div>
          </div>
        </SheetHeader>

        <SheetBody className="space-y-6">
          <div className="border border-[#31343E] rounded-xl p-4 bg-[#1E2027] space-y-3">
            <div className="flex items-center justify-between gap-2">
              <div className="inline-flex items-center gap-2 min-w-0">
                <Dumbbell className="h-4 w-4 text-[#258653] shrink-0" strokeWidth={2} />
                <h3 className="text-base font-black text-[#F2F3F5] truncate">{sport.name}</h3>
              </div>
              <span className="px-2.5 py-0.5 rounded-md text-sm font-bold border bg-[#258653]/20 text-[#A7B9A5] border-[#258653]/40 shrink-0">
                Propio
              </span>
            </div>

            <div className="flex items-center gap-2 text-sm text-[#9497A1]">
              <Users className="h-4 w-4 text-[#258653] shrink-0" strokeWidth={1.75} />
              <span>Máx. {sport.maxPlayers} jugadores</span>
            </div>
          </div>

          {isBlockedByKnownUsage ? (
            <div className="bg-red-950/30 border border-red-800/50 rounded-xl p-4 space-y-2.5">
              <div className="flex items-start gap-2.5 text-red-300">
                <ShieldAlert className="h-5 w-5 text-red-400 shrink-0 mt-0.5" strokeWidth={2} />
                <div className="space-y-1">
                  <h4 className="text-sm font-bold uppercase tracking-wider text-red-300">
                    Eliminación bloqueada por uso activo
                  </h4>
                  <p className="text-sm text-red-200 leading-relaxed">
                    No es posible eliminar <strong>{sport.name}</strong> mientras permanezca
                    vinculado a los siguientes registros activos:
                  </p>
                </div>
              </div>
              <ul className="list-disc pl-8 space-y-1 text-sm text-red-200">
                {activeDependencies.map((dep) => (
                  <li key={dep}>{dep}</li>
                ))}
              </ul>
              <p className="text-sm text-[#9497A1] pt-1">
                Retirá este deporte de esas canchas, torneos o reservas futuras para habilitar su
                baja.
              </p>
            </div>
          ) : (
            <div className="bg-amber-950/20 border border-amber-800/40 rounded-xl p-4 space-y-2">
              <div className="flex items-center gap-2 text-sm font-bold uppercase tracking-wider text-amber-400">
                <AlertTriangle className="h-4 w-4 text-amber-500 shrink-0" strokeWidth={2} />
                <span>Consecuencias de la baja</span>
              </div>
              <p className="text-sm text-[#F2F3F5] leading-relaxed">
                El deporte <strong>{sport.name}</strong> dejará de estar disponible para nuevas
                canchas, torneos y cupones de tu complejo.
              </p>
              <p className="text-sm text-[#9497A1] leading-relaxed">
                Los turnos pasados, torneos finalizados y registros históricos conservarán su
                referencia intacta.
              </p>
            </div>
          )}

          {conflictError && (
            <div className="bg-red-950/30 border border-red-800/50 rounded-xl p-4 flex items-start gap-2.5 text-red-300">
              <ShieldAlert className="h-5 w-5 text-red-400 shrink-0 mt-0.5" strokeWidth={2} />
              <div className="space-y-1">
                <h4 className="text-sm font-bold uppercase tracking-wider text-red-300">
                  Operación bloqueada por el servidor
                </h4>
                <p className="text-sm leading-relaxed text-red-200">{conflictError}</p>
              </div>
            </div>
          )}
        </SheetBody>

        <SheetFooter className="justify-between gap-3 border-t border-[#31343E]">
          <button
            type="button"
            onClick={onClose}
            disabled={deleteMutation.isPending}
            className="min-h-[44px] px-5 py-2 text-sm font-bold uppercase tracking-wider text-[#9497A1] hover:text-[#F2F3F5] bg-[#22242B] border border-[#31343E] hover:bg-[#2d3039] rounded-xl transition-colors cursor-pointer disabled:opacity-50"
          >
            Cancelar
          </button>

          <button
            type="button"
            onClick={() => void handleConfirmDelete()}
            disabled={deleteMutation.isPending || isBlockedByKnownUsage}
            className="min-h-[44px] px-6 py-2 text-sm font-bold uppercase tracking-wider text-white bg-red-600 hover:bg-red-700 rounded-xl transition-colors inline-flex items-center justify-center gap-2 cursor-pointer disabled:opacity-50 disabled:cursor-not-allowed shadow-md"
          >
            <Trash2 className="h-4 w-4" strokeWidth={2} />
            <span>{deleteMutation.isPending ? 'Eliminando...' : 'Eliminar deporte'}</span>
          </button>
        </SheetFooter>
      </div>
    </Sheet>
  )
}
