import React from 'react'
import { cn } from '@/lib/utils'
import multisportLogoImg from '@/assets/brand/multisport-logo.png'

interface MultiSportLogoProps {
  className?: string
  iconClassName?: string
  showText?: boolean
  variant?: 'light' | 'dark'
  accent?: 'sport' | 'neutral' | 'red'
}

export const MultiSportLogo: React.FC<MultiSportLogoProps> = ({
  className = '',
  iconClassName = '',
  showText = true,
  variant = 'light',
  accent = 'sport',
}) => {
  const isDark = variant === 'dark'
  const isSport = accent === 'sport' || accent === 'red'

  return (
    <div className={cn('inline-flex items-center gap-2.5 select-none', className)}>
      <img
        src={multisportLogoImg}
        alt="MultiSport"
        className={cn(
          'h-11 w-11 shrink-0 object-contain drop-shadow-sm',
          iconClassName
        )}
      />

      {showText && (
        <span className="flex items-baseline gap-0.5">
          <span
            className={cn(
              'font-black text-xl tracking-tight lowercase',
              isDark ? 'text-neutral-950' : 'text-white'
            )}
          >
            multisport
          </span>
          <span
            className={cn(
              'text-sm font-bold leading-none',
              isSport ? 'text-brand-sport' : 'text-neutral-400'
            )}
          >
            ®
          </span>
        </span>
      )}
    </div>
  )
}
