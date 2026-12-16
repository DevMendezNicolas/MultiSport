import React from 'react'
import { CourtImageFrame } from './CourtImageFrame'
import { resolveCourtVisualByKey } from './CourtVisualSystem'

interface CourtImagePreviewProps {
  imageKey: string
  surfaceType: string
  isCovered: boolean
  hasLighting: boolean
  durationMinutes: number
  basePrice: number
}

export const CourtImagePreview: React.FC<CourtImagePreviewProps> = ({
  imageKey,
  surfaceType,
  isCovered,
  hasLighting,
  durationMinutes,
  basePrice,
}) => {
  const visual = React.useMemo(() => resolveCourtVisualByKey(imageKey), [imageKey])

  const formattedPrice = React.useMemo(() => {
    return new Intl.NumberFormat('es-AR', {
      style: 'currency',
      currency: 'ARS',
      maximumFractionDigits: 0,
    }).format(basePrice || 0)
  }, [basePrice])

  return (
    <aside className="bg-[#1E2027] border border-[#31343E] rounded-2xl p-5 flex flex-col justify-between shadow-xl sticky top-24 space-y-5">
      <div>
        <div className="flex items-center justify-between gap-2 border-b border-[#31343E] pb-3 mb-4">
          <h3 className="text-sm font-bold uppercase tracking-wider text-[#F2F3F5] font-headline">
            Vista Previa de Cancha
          </h3>
          <span className="text-sm font-mono font-bold text-[#327357] bg-[#258653]/15 px-2.5 py-0.5 rounded-md border border-[#327357]/30 truncate max-w-[180px]">
            {visual.label}
          </span>
        </div>

        <CourtImageFrame
          src={visual.imageUrl}
          alt={visual.caption}
          fallbackLabel={visual.label}
          loading="eager"
          fit={visual.kind === 'sticker' ? 'contain' : 'cover'}
          className="border border-[#31343E] rounded-xl"
          imgClassName="transition-all duration-300"
        />
      </div>

      {/* Ficha Técnica de la Configuración en Tiempo Real */}
      <div className="pt-2 border-t border-[#31343E] space-y-2.5">
        <div className="text-sm font-mono font-bold uppercase tracking-wider text-[#9497A1]">
          Parámetros Asignados
        </div>

        <div className="bg-[#16181D] border border-[#31343E] rounded-xl p-2.5">
          <span className="text-sm font-mono font-bold text-[#9497A1] uppercase block">
            Superficie
          </span>
          <span className="font-bold text-[#F2F3F5] text-sm">
            {surfaceType || 'Sin especificar'}
          </span>
        </div>

        <div className="grid grid-cols-2 gap-2 text-sm">
          <div className="bg-[#16181D] border border-[#31343E] rounded-xl p-2.5">
            <span className="text-sm font-mono font-bold text-[#9497A1] uppercase block">
              Tarifa Base
            </span>
            <span className="font-bold font-mono text-[#327357] text-base">{formattedPrice}</span>
          </div>

          <div className="bg-[#16181D] border border-[#31343E] rounded-xl p-2.5">
            <span className="text-sm font-mono font-bold text-[#9497A1] uppercase block">
              Duración Turno
            </span>
            <span className="font-bold font-mono text-[#F2F3F5] text-base">
              {durationMinutes || 60} min
            </span>
          </div>

          <div className="bg-[#16181D] border border-[#31343E] rounded-xl p-2.5">
            <span className="text-sm font-mono font-bold text-[#9497A1] uppercase block">
              Estructura
            </span>
            <span className="font-bold text-[#F2F3F5] text-sm">
              {isCovered ? 'Techada' : 'Al aire libre'}
            </span>
          </div>

          <div className="bg-[#16181D] border border-[#31343E] rounded-xl p-2.5">
            <span className="text-sm font-mono font-bold text-[#9497A1] uppercase block">
              Iluminación
            </span>
            <span className="font-bold text-[#F2F3F5] text-sm">
              {hasLighting ? 'Sí (LED)' : 'No'}
            </span>
          </div>
        </div>
      </div>
    </aside>
  )
}
