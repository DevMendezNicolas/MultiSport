import React, { useMemo, useState } from 'react'
import {
  AlertCircle,
  Dumbbell,
  Pencil,
  Plus,
  RefreshCw,
  RotateCcw,
  Search,
  Trash2,
  Users,
  X,
} from 'lucide-react'
import { toast } from 'sonner'
import { AlertDialog } from '@/components/ui/alert-dialog'
import { Skeleton } from '@/components/ui/skeleton'
import { cn } from '@/lib/utils'
import { extractSportApiError } from '../api/sportsApi'
import { CustomSportFormSheet } from '../components/CustomSportFormSheet'
import {
  useDeleteCustomSport,
  useDisableBaseSport,
  useEnableBaseSport,
  useSportsCatalog,
} from '../hooks/useSportsCatalog'
import type { ComplexSportItemResponse } from '../types'

function hasActiveUsage(sport: ComplexSportItemResponse): boolean {
  return (
    sport.activeCourtsCount > 0 ||
    sport.activeTournamentsCount > 0 ||
    sport.futureBookingsCount > 0 ||
    sport.activeRecurringRulesCount > 0
  )
}

function buildUsageSummary(sport: ComplexSportItemResponse): string {
  const parts: string[] = []
  if (sport.activeCourtsCount > 0) {
    parts.push(`${sport.activeCourtsCount} cancha${sport.activeCourtsCount === 1 ? '' : 's'}`)
  }
  if (sport.activeTournamentsCount > 0) {
    parts.push(`${sport.activeTournamentsCount} torneo${sport.activeTournamentsCount === 1 ? '' : 's'}`)
  }
  if (sport.activeRecurringRulesCount > 0) {
    parts.push(
      `${sport.activeRecurringRulesCount} turno${sport.activeRecurringRulesCount === 1 ? '' : 's'} fijo${sport.activeRecurringRulesCount === 1 ? '' : 's'}`
    )
  }
  if (sport.futureBookingsCount > 0) {
    parts.push(
      `${sport.futureBookingsCount} reserva${sport.futureBookingsCount === 1 ? '' : 's'} futura${sport.futureBookingsCount === 1 ? '' : 's'}`
    )
  }
  return parts.join(' · ')
}

export const SportsManagementPage: React.FC = () => {
  const { data: catalog, isLoading, isError, refetch } = useSportsCatalog()
  const enableMutation = useEnableBaseSport()
  const disableMutation = useDisableBaseSport()
  const deleteMutation = useDeleteCustomSport()

  const [searchQuery, setSearchQuery] = useState('')
  const [sheetOpen, setSheetOpen] = useState(false)
  const [editingSport, setEditingSport] = useState<ComplexSportItemResponse | null>(null)
  const [deletingSport, setDeletingSport] = useState<ComplexSportItemResponse | null>(null)
  const [busySportId, setBusySportId] = useState<string | null>(null)

  const enabledSports = useMemo(() => catalog?.enabledSports ?? [], [catalog])
  const disabledBaseSports = useMemo(() => catalog?.disabledBaseSports ?? [], [catalog])

  const filteredEnabled = useMemo(() => {
    const q = searchQuery.trim().toLowerCase()
    if (!q) return enabledSports
    return enabledSports.filter((s) => s.name.toLowerCase().includes(q))
  }, [enabledSports, searchQuery])

  const filteredDisabledBase = useMemo(() => {
    const q = searchQuery.trim().toLowerCase()
    if (!q) return disabledBaseSports
    return disabledBaseSports.filter((s) => s.name.toLowerCase().includes(q))
  }, [disabledBaseSports, searchQuery])

  const handleOpenCreate = () => {
    setEditingSport(null)
    setSheetOpen(true)
  }

  const handleOpenEdit = (sport: ComplexSportItemResponse) => {
    setEditingSport(sport)
    setSheetOpen(true)
  }

  const handleDisableBase = async (sport: ComplexSportItemResponse) => {
    setBusySportId(sport.id)
    try {
      await disableMutation.mutateAsync(sport.id)
      toast.success(`Deporte "${sport.name}" quitado de tu complejo.`)
    } catch (error) {
      toast.error(extractSportApiError(error, 'No se pudo quitar el deporte.'))
    } finally {
      setBusySportId(null)
    }
  }

  const handleEnableBase = async (sport: ComplexSportItemResponse) => {
    setBusySportId(sport.id)
    try {
      await enableMutation.mutateAsync(sport.id)
      toast.success(`Deporte "${sport.name}" habilitado en tu complejo.`)
    } catch (error) {
      toast.error(extractSportApiError(error, 'No se pudo habilitar el deporte.'))
    } finally {
      setBusySportId(null)
    }
  }

  const handleConfirmDeleteCustom = async () => {
    if (!deletingSport) return
    try {
      await deleteMutation.mutateAsync(deletingSport.id)
      toast.success(`Deporte propio "${deletingSport.name}" eliminado.`)
      setDeletingSport(null)
    } catch (error) {
      toast.error(extractSportApiError(error, 'No se pudo eliminar el deporte.'))
      setDeletingSport(null)
    }
  }

  const customCount = enabledSports.filter((s) => s.isCustom).length

  return (
    <div className="space-y-6 pb-12">
      <section className="bg-[#16181D] border border-[#31343E] rounded-2xl p-6 sm:p-8 space-y-6">
        <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4 pb-6 border-b border-[#31343E]">
          <div>
            <h1 className="text-2xl sm:text-3xl font-black tracking-tight text-[#F2F3F5] font-headline">
              Deportes
            </h1>
            <p className="text-sm text-[#9497A1] mt-1">
              {isLoading
                ? 'Cargando catálogo del complejo...'
                : isError
                  ? 'No se pudo cargar el catálogo de deportes'
                  : `${enabledSports.length} habilitado(s) · ${customCount} propio(s)`}
            </p>
          </div>

          <button
            type="button"
            onClick={handleOpenCreate}
            className="min-h-[44px] px-5 rounded-xl bg-[#258653] hover:bg-[#1E6E44] text-white text-sm font-bold inline-flex items-center justify-center gap-2 transition-colors cursor-pointer self-start sm:self-auto"
          >
            <Plus className="h-4 w-4" strokeWidth={2} />
            <span>Nuevo deporte</span>
          </button>
        </div>

        <div className="relative max-w-md">
          <Search className="h-4 w-4 text-[#9497A1] absolute left-3.5 top-3.5" strokeWidth={1.75} />
          <input
            type="text"
            value={searchQuery}
            onChange={(e) => setSearchQuery(e.target.value)}
            placeholder="Buscar deporte..."
            className="w-full min-h-[44px] text-base sm:text-sm rounded-xl border border-[#31343E] bg-[#22242B] pl-10 pr-3.5 text-[#F2F3F5] placeholder:text-[#9497A1]/70 focus:border-[#258653] outline-hidden"
          />
        </div>
      </section>

      {isLoading ? (
        <div className="grid grid-cols-1 md:grid-cols-2 xl:grid-cols-3 gap-4">
          <Skeleton className="h-36 rounded-2xl bg-[#22242B]" />
          <Skeleton className="h-36 rounded-2xl bg-[#22242B]" />
          <Skeleton className="h-36 rounded-2xl bg-[#22242B]" />
          <Skeleton className="h-36 rounded-2xl bg-[#22242B]" />
          <Skeleton className="h-36 rounded-2xl bg-[#22242B]" />
          <Skeleton className="h-36 rounded-2xl bg-[#22242B]" />
        </div>
      ) : isError ? (
        <section className="rounded-2xl border border-red-500/40 bg-red-950/20 p-10 text-center space-y-4">
          <AlertCircle className="h-10 w-10 text-red-400 mx-auto" strokeWidth={1.75} />
          <div className="space-y-1">
            <h2 className="text-lg font-headline font-bold text-[#F2F3F5]">
              Error al cargar los deportes
            </h2>
            <p className="text-sm text-[#9497A1] max-w-md mx-auto">
              Ocurrió un problema al consultar el servidor. Intentá nuevamente.
            </p>
          </div>
          <button
            type="button"
            onClick={() => void refetch()}
            className="min-h-[44px] px-5 rounded-xl bg-[#22242B] hover:bg-[#31343E] border border-[#31343E] text-[#F2F3F5] text-sm font-bold inline-flex items-center gap-2 cursor-pointer"
          >
            <RefreshCw className="h-4 w-4" strokeWidth={2} />
            <span>Reintentar</span>
          </button>
        </section>
      ) : (
        <div className="space-y-8">
          <section className="space-y-4">
            <h2 className="text-base font-headline font-bold text-[#F2F3F5]">
              Habilitados en tu complejo ({filteredEnabled.length})
            </h2>

            {filteredEnabled.length === 0 ? (
              <div className="rounded-2xl border border-[#31343E] bg-[#16181D] p-10 text-center space-y-3">
                <Dumbbell className="h-8 w-8 text-[#9497A1] mx-auto" strokeWidth={1.75} />
                <p className="text-sm font-semibold text-[#F2F3F5]">
                  No hay deportes habilitados que coincidan con tu búsqueda
                </p>
              </div>
            ) : (
              <div className="grid grid-cols-1 md:grid-cols-2 xl:grid-cols-3 gap-4">
                {filteredEnabled.map((sport) => {
                  const inUse = hasActiveUsage(sport)
                  const usageSummary = buildUsageSummary(sport)
                  const isBusy = busySportId === sport.id

                  return (
                    <article
                      key={sport.id}
                      className="rounded-2xl border border-[#31343E] bg-[#16181D] p-5 flex flex-col justify-between gap-4"
                    >
                      <div className="space-y-3">
                        <div className="flex items-start justify-between gap-2">
                          <h3 className="text-base font-headline font-bold text-[#F2F3F5] truncate">
                            {sport.name}
                          </h3>
                          <span
                            className={cn(
                              'px-2.5 py-0.5 rounded-md text-sm font-bold border shrink-0',
                              sport.isCustom
                                ? 'bg-[#258653]/20 text-[#A7B9A5] border-[#258653]/40'
                                : 'bg-[#22242B] text-[#9497A1] border-[#31343E]'
                            )}
                          >
                            {sport.isCustom ? 'Propio' : 'Base'}
                          </span>
                        </div>

                        <div className="flex items-center gap-2 text-sm text-[#9497A1]">
                          <Users className="h-3.5 w-3.5 text-[#258653] shrink-0" strokeWidth={1.75} />
                          <span>Máx. {sport.maxPlayers} jugadores</span>
                        </div>

                        {inUse ? (
                          <p className="text-sm text-[#A7B9A5] bg-[#164734]/30 border border-[#258653]/30 rounded-lg px-3 py-2">
                            En uso activo: {usageSummary}
                          </p>
                        ) : (
                          <p className="text-sm text-[#9497A1]">Sin canchas ni torneos activos asociados</p>
                        )}
                      </div>

                      <div className="flex items-center justify-end gap-2 pt-3 border-t border-[#31343E]">
                        {sport.isCustom ? (
                          <>
                            <button
                              type="button"
                              onClick={() => handleOpenEdit(sport)}
                              className="min-h-[44px] px-3.5 rounded-xl border border-[#31343E] bg-[#22242B] hover:bg-[#2B2E37] text-[#F2F3F5] text-sm font-bold inline-flex items-center gap-1.5 transition-colors cursor-pointer"
                            >
                              <Pencil className="h-3.5 w-3.5" strokeWidth={2} />
                              <span>Editar</span>
                            </button>
                            <button
                              type="button"
                              disabled={inUse || deleteMutation.isPending}
                              onClick={() => setDeletingSport(sport)}
                              title={
                                inUse
                                  ? `No se puede eliminar mientras esté en uso (${usageSummary})`
                                  : 'Eliminar deporte propio'
                              }
                              className={cn(
                                'min-h-[44px] px-3.5 rounded-xl border text-sm font-bold inline-flex items-center gap-1.5 transition-colors',
                                inUse
                                  ? 'border-[#31343E] bg-[#22242B]/50 text-[#9497A1]/50 cursor-not-allowed'
                                  : 'border-red-500/40 bg-red-950/30 hover:bg-red-950/60 text-red-300 cursor-pointer'
                              )}
                            >
                              <Trash2 className="h-3.5 w-3.5" strokeWidth={2} />
                              <span>Eliminar</span>
                            </button>
                          </>
                        ) : (
                          <button
                            type="button"
                            disabled={inUse || isBusy}
                            onClick={() => void handleDisableBase(sport)}
                            title={
                              inUse
                                ? `No se puede quitar mientras esté en uso (${usageSummary})`
                                : 'Quitar deporte del complejo'
                            }
                            className={cn(
                              'min-h-[44px] px-3.5 rounded-xl border text-sm font-bold inline-flex items-center gap-1.5 transition-colors',
                              inUse
                                ? 'border-[#31343E] bg-[#22242B]/50 text-[#9497A1]/50 cursor-not-allowed'
                                : 'border-[#31343E] bg-[#22242B] hover:border-red-500/40 hover:text-red-300 text-[#9497A1] cursor-pointer'
                            )}
                          >
                            <X className="h-3.5 w-3.5" strokeWidth={2} />
                            <span>{isBusy ? 'Quitando...' : 'Quitar'}</span>
                          </button>
                        )}
                      </div>
                    </article>
                  )
                })}
              </div>
            )}
          </section>

          {disabledBaseSports.length > 0 && (
            <section className="space-y-4">
              <h2 className="text-base font-headline font-bold text-[#F2F3F5]">
                Catálogo base disponible ({filteredDisabledBase.length})
              </h2>

              {filteredDisabledBase.length === 0 ? (
                <p className="text-sm text-[#9497A1]">
                  Ningún deporte base deshabilitado coincide con la búsqueda.
                </p>
              ) : (
                <div className="grid grid-cols-1 md:grid-cols-2 xl:grid-cols-3 gap-4">
                  {filteredDisabledBase.map((sport) => {
                    const isBusy = busySportId === sport.id
                    return (
                      <article
                        key={sport.id}
                        className="rounded-2xl border border-[#31343E] bg-[#16181D]/70 p-5 flex items-center justify-between gap-4"
                      >
                        <div className="min-w-0">
                          <h3 className="text-sm font-headline font-bold text-[#F2F3F5] truncate">
                            {sport.name}
                          </h3>
                          <p className="text-sm text-[#9497A1] mt-0.5">
                            Máx. {sport.maxPlayers} jugadores
                          </p>
                        </div>

                        <button
                          type="button"
                          disabled={isBusy}
                          onClick={() => void handleEnableBase(sport)}
                          className="min-h-[44px] px-4 rounded-xl bg-[#258653] hover:bg-[#1E6E44] text-white text-sm font-bold inline-flex items-center gap-1.5 transition-colors cursor-pointer shrink-0 disabled:opacity-50"
                        >
                          <RotateCcw className="h-3.5 w-3.5" strokeWidth={2} />
                          <span>{isBusy ? 'Habilitando...' : 'Habilitar'}</span>
                        </button>
                      </article>
                    )
                  })}
                </div>
              )}
            </section>
          )}
        </div>
      )}

      <CustomSportFormSheet
        isOpen={sheetOpen}
        editingSport={editingSport}
        onClose={() => {
          setSheetOpen(false)
          setEditingSport(null)
        }}
      />

      <AlertDialog
        isOpen={Boolean(deletingSport)}
        onClose={() => setDeletingSport(null)}
        onConfirm={() => void handleConfirmDeleteCustom()}
        title={`Eliminar "${deletingSport?.name ?? ''}"`}
        description="Este deporte propio dejará de estar disponible para nuevas canchas y torneos en tu complejo. Los registros históricos conservarán su referencia."
        confirmText="Eliminar deporte"
        cancelText="Cancelar"
        isDestructive
        isLoading={deleteMutation.isPending}
      />
    </div>
  )
}
