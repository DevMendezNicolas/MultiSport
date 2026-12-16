import React from 'react'
import { cn } from '@/lib/utils'
import type { CouponEffectiveStatus } from '../types'

interface CouponStatusBadgeProps {
  status: CouponEffectiveStatus
  className?: string
}

const STATUS_META: Record<
  CouponEffectiveStatus,
  { label: string; styles: string }
> = {
  active: {
    label: 'Vigente',
    styles: 'bg-[#258653]/15 text-[#4ADE80] border-[#258653]/40',
  },
  scheduled: {
    label: 'Programado',
    styles: 'bg-sky-500/15 text-sky-300 border-sky-500/40',
  },
  exhausted: {
    label: 'Agotado',
    styles: 'bg-amber-500/15 text-amber-300 border-amber-500/40',
  },
  expired: {
    label: 'Caducado',
    styles: 'bg-[#17181C] text-[#9497A1] border-[#31343E]',
  },
  cancelled: {
    label: 'Cancelado',
    styles: 'bg-red-500/15 text-red-400 border-red-500/40',
  },
}

export const CouponStatusBadge: React.FC<CouponStatusBadgeProps> = ({
  status,
  className,
}) => {
  const meta = STATUS_META[status] ?? STATUS_META.expired
  return (
    <span
      className={cn(
        'inline-flex items-center px-2.5 py-1 rounded-md text-sm font-bold border whitespace-nowrap',
        meta.styles,
        className
      )}
    >
      {meta.label}
    </span>
  )
}
