import React, { useState } from 'react'
import { Check, Image as ImageIcon, Layers } from 'lucide-react'
import { cn } from '@/lib/utils'
import {
  COURT_PHOTO_OPTIONS,
  COURT_STICKER_OPTIONS,
  normalizeCourtImageKey,
  type CourtImageKey,
  type CourtImageOption,
} from './CourtVisualSystem'

interface CourtImagePickerProps {
  value: CourtImageKey
  onChange: (nextKey: CourtImageKey) => void
}

type GalleryTab = 'stickers' | 'photos'

export const CourtImagePicker: React.FC<CourtImagePickerProps> = ({ value, onChange }) => {
  const safeValue = normalizeCourtImageKey(value)
  const initialTab: GalleryTab = safeValue.startsWith('photo-') ? 'photos' : 'stickers'
  const [activeTab, setActiveTab] = useState<GalleryTab>(initialTab)

  const options: readonly CourtImageOption[] =
    activeTab === 'stickers' ? COURT_STICKER_OPTIONS : COURT_PHOTO_OPTIONS

  return (
    <div className="space-y-3 pt-2 border-t border-[#31343E]">
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-2">
        <div>
          <label className="text-sm font-mono uppercase font-bold text-[#9497A1] tracking-wider block">
            Imagen de la Cancha
          </label>
          <span className="text-sm text-[#9497A1]">
            Independiente del deporte y la superficie escrita
          </span>
        </div>

        <div className="inline-flex rounded-xl bg-[#16181D] border border-[#31343E] p-1 self-start sm:self-auto">
          <button
            type="button"
            onClick={() => setActiveTab('stickers')}
            className={cn(
              'min-h-[38px] px-3 py-1.5 rounded-lg text-sm font-semibold inline-flex items-center gap-1.5 transition-colors cursor-pointer',
              activeTab === 'stickers'
                ? 'bg-[#258653] text-white'
                : 'text-[#9497A1] hover:text-[#F2F3F5]'
            )}
          >
            <Layers className="h-4 w-4" strokeWidth={1.75} />
            <span>Ilustraciones ({COURT_STICKER_OPTIONS.length})</span>
          </button>
          <button
            type="button"
            onClick={() => setActiveTab('photos')}
            className={cn(
              'min-h-[38px] px-3 py-1.5 rounded-lg text-sm font-semibold inline-flex items-center gap-1.5 transition-colors cursor-pointer',
              activeTab === 'photos'
                ? 'bg-[#258653] text-white'
                : 'text-[#9497A1] hover:text-[#F2F3F5]'
            )}
          >
            <ImageIcon className="h-4 w-4" strokeWidth={1.75} />
            <span>Fotografías ({COURT_PHOTO_OPTIONS.length})</span>
          </button>
        </div>
      </div>

      <div className="grid grid-cols-2 sm:grid-cols-4 gap-2.5">
        {options.map((opt) => {
          const isSelected = safeValue === opt.key
          return (
            <button
              key={opt.key}
              type="button"
              onClick={() => onChange(opt.key)}
              aria-pressed={isSelected}
              className={cn(
                'group rounded-xl border text-left overflow-hidden transition-all cursor-pointer flex flex-col bg-[#16181D]',
                isSelected
                  ? 'border-[#258653] ring-2 ring-[#258653]/40'
                  : 'border-[#31343E] hover:border-[#258653]/60'
              )}
            >
              <div className="w-full aspect-video bg-[#111215] flex items-center justify-center overflow-hidden border-b border-[#31343E]">
                <img
                  src={opt.imageUrl}
                  alt={opt.caption}
                  loading="lazy"
                  decoding="async"
                  className={cn(
                    'w-full h-full transition-transform duration-300 group-hover:scale-105',
                    opt.kind === 'sticker' ? 'object-contain p-2' : 'object-cover'
                  )}
                />
              </div>
              <div className="px-2.5 py-2 flex items-center justify-between gap-1.5 min-h-[40px]">
                <span
                  className={cn(
                    'text-sm font-semibold truncate',
                    isSelected ? 'text-[#4ADE80]' : 'text-[#F2F3F5]'
                  )}
                >
                  {opt.label}
                </span>
                {isSelected && (
                  <Check className="h-4 w-4 shrink-0 text-[#4ADE80]" strokeWidth={2.5} />
                )}
              </div>
            </button>
          )
        })}
      </div>
    </div>
  )
}
