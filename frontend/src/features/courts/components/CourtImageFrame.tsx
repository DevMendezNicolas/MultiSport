import React, { useState } from 'react'
import { ImageOff } from 'lucide-react'
import { cn } from '@/lib/utils'

export interface CourtImageFrameProps {
  src?: string | null
  alt: string
  fallbackLabel?: string
  loading?: 'eager' | 'lazy'
  className?: string
  imgClassName?: string
}

export const CourtImageFrame: React.FC<CourtImageFrameProps> = ({
  src,
  alt,
  fallbackLabel,
  loading = 'lazy',
  className,
  imgClassName,
}) => {
  const [failedSrc, setFailedSrc] = useState<string | null>(null)
  const showFallback = !src || failedSrc === src

  return (
    <div
      className={cn(
        'relative w-full aspect-video overflow-hidden bg-[#16181D]',
        className
      )}
    >
      {showFallback ? (
        <div
          role="img"
          aria-label={alt}
          className="w-full h-full flex flex-col items-center justify-center gap-2 px-4 text-center bg-[#16181D] text-[#9497A1]"
        >
          <ImageOff className="h-7 w-7 text-[#9497A1]/80 shrink-0" strokeWidth={1.75} />
          <span className="text-sm font-medium text-[#9497A1] line-clamp-2 max-w-[260px]">
            {fallbackLabel || alt || 'Imagen de cancha no disponible'}
          </span>
        </div>
      ) : (
        <img
          src={src}
          alt={alt}
          loading={loading}
          decoding="async"
          onError={() => setFailedSrc(src)}
          className={cn('w-full h-full object-cover object-center', imgClassName)}
        />
      )}
    </div>
  )
}
