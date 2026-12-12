import React, { useState } from 'react'
import { AlertCircle, Check } from 'lucide-react'
import { toast } from 'sonner'
import { Sheet, SheetBody, SheetFooter, SheetHeader } from '@/components/ui/sheet'
import { extractSportApiError } from '../api/sportsApi'
import { useCreateCustomSport, useUpdateCustomSport } from '../hooks/useSportsCatalog'
import type { ComplexSportItemResponse } from '../types'

interface CustomSportFormSheetProps {
  isOpen: boolean
  editingSport: ComplexSportItemResponse | null
  onClose: () => void
}

const CustomSportFormContent: React.FC<{
  editingSport: ComplexSportItemResponse | null
  onClose: () => void
}> = ({ editingSport, onClose }) => {
  const isEditing = Boolean(editingSport)
  const [name, setName] = useState(editingSport?.name ?? '')
  const [maxPlayers, setMaxPlayers] = useState(editingSport?.maxPlayers ?? 10)
  const [errorMessage, setErrorMessage] = useState<string | null>(null)

  const createMutation = useCreateCustomSport()
  const updateMutation = useUpdateCustomSport()
  const isSubmitting = createMutation.isPending || updateMutation.isPending

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    setErrorMessage(null)

    const trimmedName = name.trim()
    if (trimmedName.length < 2) {
      setErrorMessage('El nombre del deporte debe tener al menos 2 caracteres.')
      return
    }
    if (!Number.isInteger(maxPlayers) || maxPlayers < 1 || maxPlayers > 50) {
      setErrorMessage('La cantidad máxima de jugadores debe estar entre 1 y 50.')
      return
    }

    try {
      if (editingSport) {
        await updateMutation.mutateAsync({
          id: editingSport.id,
          payload: {
            name: trimmedName,
            maxPlayers,
            iconUrl: editingSport.iconUrl,
          },
        })
        toast.success(`Deporte "${trimmedName}" actualizado.`)
      } else {
        await createMutation.mutateAsync({
          name: trimmedName,
          maxPlayers,
        })
        toast.success(`Deporte "${trimmedName}" agregado al complejo.`)
      }
      onClose()
    } catch (error) {
      setErrorMessage(
        extractSportApiError(
          error,
          isEditing ? 'No se pudo actualizar el deporte.' : 'No se pudo crear el deporte.'
        )
      )
    }
  }

  return (
    <form onSubmit={handleSubmit} className="flex flex-col flex-1 min-h-0">
      <SheetHeader onClose={onClose}>
        <h2 className="text-base sm:text-lg font-headline font-black text-[#F2F3F5] truncate">
          {isEditing ? 'Editar deporte propio' : 'Nuevo deporte del complejo'}
        </h2>
      </SheetHeader>

      <SheetBody className="space-y-5">
        {errorMessage && (
          <div className="rounded-xl border border-red-500/40 bg-red-950/30 p-3.5 flex items-start gap-2.5 text-sm text-red-200">
            <AlertCircle className="h-4 w-4 text-red-400 shrink-0 mt-0.5" strokeWidth={2} />
            <span>{errorMessage}</span>
          </div>
        )}

        <div className="space-y-1.5">
          <label htmlFor="custom-sport-name" className="block text-sm font-semibold text-[#9497A1]">
            Nombre del deporte *
          </label>
          <input
            id="custom-sport-name"
            type="text"
            value={name}
            onChange={(e) => setName(e.target.value)}
            maxLength={100}
            placeholder="Ej: Futsal, Squash, Beach Voley"
            autoFocus
            className="w-full min-h-[44px] text-base sm:text-sm rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5] placeholder:text-[#9497A1]/60 focus:border-[#258653] outline-hidden"
          />
        </div>

        <div className="space-y-1.5">
          <label
            htmlFor="custom-sport-max-players"
            className="block text-sm font-semibold text-[#9497A1]"
          >
            Máximo de jugadores en cancha *
          </label>
          <input
            id="custom-sport-max-players"
            type="number"
            min={1}
            max={50}
            value={maxPlayers}
            onChange={(e) => {
              const parsed = Number.parseInt(e.target.value, 10)
              setMaxPlayers(Number.isNaN(parsed) ? 1 : parsed)
            }}
            className="w-full min-h-[44px] text-base sm:text-sm font-mono rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
          />
          <p className="text-sm text-[#9497A1]">
            Se utiliza como capacidad de referencia al crear canchas y torneos en tu complejo.
          </p>
        </div>
      </SheetBody>

      <SheetFooter>
        <button
          type="button"
          onClick={onClose}
          disabled={isSubmitting}
          className="min-h-[44px] px-4 rounded-xl border border-[#31343E] bg-[#22242B] text-sm font-bold text-[#9497A1] hover:text-white transition-colors cursor-pointer disabled:opacity-50"
        >
          Cancelar
        </button>
        <button
          type="submit"
          disabled={isSubmitting}
          className="min-h-[44px] px-5 rounded-xl bg-[#258653] hover:bg-[#1E6E44] text-white text-sm font-bold inline-flex items-center gap-2 transition-colors cursor-pointer disabled:opacity-50"
        >
          <Check className="h-4 w-4" strokeWidth={2} />
          <span>{isSubmitting ? 'Guardando...' : isEditing ? 'Guardar cambios' : 'Crear deporte'}</span>
        </button>
      </SheetFooter>
    </form>
  )
}

export const CustomSportFormSheet: React.FC<CustomSportFormSheetProps> = ({
  isOpen,
  editingSport,
  onClose,
}) => {
  return (
    <Sheet isOpen={isOpen} onClose={onClose} side="right">
      <CustomSportFormContent
        key={editingSport?.id ?? 'new-custom-sport'}
        editingSport={editingSport}
        onClose={onClose}
      />
    </Sheet>
  )
}
