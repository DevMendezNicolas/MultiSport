import React, { useEffect, useState } from 'react'
import { Building2, User } from 'lucide-react'
import { Sheet, SheetBody, SheetFooter, SheetHeader } from '@/components/ui/sheet'
import { cn } from '@/lib/utils'
import { useCreateCustomer, useUpdateCustomer } from '../hooks/useCustomers'
import type { CustomerDetailResponse, CustomerSummaryDto, CustomerType } from '../types'

interface CustomerFormSheetProps {
  isOpen: boolean
  onClose: () => void
  customer?: CustomerSummaryDto | CustomerDetailResponse | null
  onSaved?: (customer: CustomerDetailResponse) => void
}

export const CustomerFormSheet: React.FC<CustomerFormSheetProps> = ({
  isOpen,
  onClose,
  customer,
  onSaved,
}) => {
  const isEditing = Boolean(customer)
  const [customerType, setCustomerType] = useState<CustomerType>('individual')
  const [name, setName] = useState('')
  const [documentNumber, setDocumentNumber] = useState('')
  const [phone, setPhone] = useState('')
  const [email, setEmail] = useState('')
  const [notes, setNotes] = useState('')
  const [formError, setFormError] = useState<string | null>(null)

  const createMutation = useCreateCustomer()
  const updateMutation = useUpdateCustomer()
  const isSubmitting = createMutation.isPending || updateMutation.isPending

  useEffect(() => {
    if (!isOpen) return
    setFormError(null)
    if (customer) {
      setCustomerType(customer.customerType)
      setName(customer.name)
      setDocumentNumber(customer.documentNumber || '')
      setPhone(customer.phone)
      setEmail(customer.email || '')
      setNotes(customer.notes || '')
    } else {
      setCustomerType('individual')
      setName('')
      setDocumentNumber('')
      setPhone('')
      setEmail('')
      setNotes('')
    }
  }, [isOpen, customer])

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    setFormError(null)

    if (!name.trim()) {
      setFormError('El nombre o razón social es obligatorio.')
      return
    }
    if (!phone.trim()) {
      setFormError('El teléfono de contacto es obligatorio.')
      return
    }

    const cleanedDoc = documentNumber.replace(/[.\-/\s]/g, '')
    if (cleanedDoc.length > 0 && !/^[0-9]{7,15}$/.test(cleanedDoc)) {
      setFormError('El DNI o CUIT/CUIL debe tener entre 7 y 15 dígitos numéricos.')
      return
    }

    const payload = {
      customerType,
      name: name.trim(),
      documentNumber: cleanedDoc.length > 0 ? cleanedDoc : null,
      phone: phone.trim(),
      email: email.trim() || null,
      notes: notes.trim() || null,
    }

    try {
      const saved = customer
        ? await updateMutation.mutateAsync({ id: customer.id, payload })
        : await createMutation.mutateAsync(payload)

      onSaved?.(saved)
      onClose()
    } catch {
      // El toast de error ya lo muestra el hook de mutación
    }
  }

  return (
    <Sheet isOpen={isOpen} onClose={onClose} side="right">
      <SheetHeader onClose={onClose}>
        <div className="flex items-center gap-3">
          <div className="h-10 w-10 rounded-xl bg-[#22242B] border border-[#31343E] flex items-center justify-center text-[#258653]">
            {customerType === 'organization' ? (
              <Building2 className="h-5 w-5" strokeWidth={1.75} />
            ) : (
              <User className="h-5 w-5" strokeWidth={1.75} />
            )}
          </div>
          <div>
            <h2 className="text-lg font-headline font-bold text-[#F2F3F5] leading-tight">
              {isEditing ? 'Editar Cliente' : 'Nuevo Cliente'}
            </h2>
            <p className="text-xs text-[#9497A1]">
              {isEditing
                ? 'Actualizá los datos de contacto e identificación'
                : 'Registrá una persona u organización en el directorio del complejo'}
            </p>
          </div>
        </div>
      </SheetHeader>

      <form onSubmit={handleSubmit} className="flex flex-col flex-1 min-h-0">
        <SheetBody className="space-y-5 bg-[#17181C]">
          {/* Tipo de cliente */}
          <div className="space-y-2">
            <label className="text-xs font-bold text-[#9497A1] block">Tipo de cliente</label>
            <div className="grid grid-cols-2 gap-2.5">
              <button
                type="button"
                onClick={() => setCustomerType('individual')}
                className={cn(
                  'min-h-[44px] px-3 py-2.5 rounded-xl border text-xs font-bold flex items-center justify-center gap-2 transition-colors cursor-pointer',
                  customerType === 'individual'
                    ? 'bg-[#258653] border-[#258653] text-white'
                    : 'bg-[#22242B] border-[#31343E] text-[#9497A1] hover:text-white'
                )}
              >
                <User className="h-4 w-4" strokeWidth={1.75} />
                <span>Persona</span>
              </button>
              <button
                type="button"
                onClick={() => setCustomerType('organization')}
                className={cn(
                  'min-h-[44px] px-3 py-2.5 rounded-xl border text-xs font-bold flex items-center justify-center gap-2 transition-colors cursor-pointer',
                  customerType === 'organization'
                    ? 'bg-[#258653] border-[#258653] text-white'
                    : 'bg-[#22242B] border-[#31343E] text-[#9497A1] hover:text-white'
                )}
              >
                <Building2 className="h-4 w-4" strokeWidth={1.75} />
                <span>Organización</span>
              </button>
            </div>
          </div>

          <div className="space-y-1.5">
            <label htmlFor="customer-name" className="text-xs font-bold text-[#9497A1] block">
              {customerType === 'organization' ? 'Razón social / Organización *' : 'Nombre completo *'}
            </label>
            <input
              id="customer-name"
              type="text"
              value={name}
              onChange={(e) => setName(e.target.value)}
              placeholder={customerType === 'organization' ? 'Ej. Tech Solutions S.A.' : 'Ej. Martín Gómez'}
              maxLength={150}
              required
              className="w-full min-h-[44px] px-3.5 py-2.5 rounded-xl bg-[#22242B] border border-[#31343E] text-base sm:text-sm text-[#F2F3F5] placeholder:text-[#9497A1]/60 outline-none focus:border-[#258653]"
            />
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
            <div className="space-y-1.5">
              <label htmlFor="customer-doc" className="text-xs font-bold text-[#9497A1] block">
                {customerType === 'organization' ? 'CUIT (opcional)' : 'DNI (opcional)'}
              </label>
              <input
                id="customer-doc"
                type="text"
                inputMode="numeric"
                value={documentNumber}
                onChange={(e) => setDocumentNumber(e.target.value)}
                placeholder={customerType === 'organization' ? '30712345678' : '35123456'}
                maxLength={20}
                className="w-full min-h-[44px] px-3.5 py-2.5 rounded-xl bg-[#22242B] border border-[#31343E] text-base sm:text-sm text-[#F2F3F5] placeholder:text-[#9497A1]/60 outline-none focus:border-[#258653]"
              />
            </div>

            <div className="space-y-1.5">
              <label htmlFor="customer-phone" className="text-xs font-bold text-[#9497A1] block">
                Teléfono *
              </label>
              <input
                id="customer-phone"
                type="tel"
                value={phone}
                onChange={(e) => setPhone(e.target.value)}
                placeholder="+54 9 11 1234-5678"
                maxLength={50}
                required
                className="w-full min-h-[44px] px-3.5 py-2.5 rounded-xl bg-[#22242B] border border-[#31343E] text-base sm:text-sm text-[#F2F3F5] placeholder:text-[#9497A1]/60 outline-none focus:border-[#258653]"
              />
            </div>
          </div>

          <div className="space-y-1.5">
            <label htmlFor="customer-email" className="text-xs font-bold text-[#9497A1] block">
              Correo electrónico (opcional)
            </label>
            <input
              id="customer-email"
              type="email"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              placeholder="contacto@ejemplo.com"
              maxLength={255}
              className="w-full min-h-[44px] px-3.5 py-2.5 rounded-xl bg-[#22242B] border border-[#31343E] text-base sm:text-sm text-[#F2F3F5] placeholder:text-[#9497A1]/60 outline-none focus:border-[#258653]"
            />
          </div>

          <div className="space-y-1.5">
            <label htmlFor="customer-notes" className="text-xs font-bold text-[#9497A1] block">
              Notas internas (opcional)
            </label>
            <textarea
              id="customer-notes"
              rows={3}
              value={notes}
              onChange={(e) => setNotes(e.target.value)}
              placeholder="Preferencias de horarios, datos de facturación o referencias de contacto"
              maxLength={1000}
              className="w-full px-3.5 py-2.5 rounded-xl bg-[#22242B] border border-[#31343E] text-base sm:text-sm text-[#F2F3F5] placeholder:text-[#9497A1]/60 outline-none focus:border-[#258653] resize-none"
            />
          </div>

          {formError && (
            <div className="p-3 rounded-xl bg-red-950/40 border border-red-500/40 text-xs font-semibold text-red-300">
              {formError}
            </div>
          )}
        </SheetBody>

        <SheetFooter className="bg-[#17181C] border-t border-[#31343E] flex items-center justify-end gap-3">
          <button
            type="button"
            onClick={onClose}
            disabled={isSubmitting}
            className="min-h-[44px] px-4 py-2 rounded-xl border border-[#31343E] bg-[#22242B] text-xs font-bold text-[#F2F3F5] hover:bg-[#2B2E36] transition-colors cursor-pointer"
          >
            Cancelar
          </button>
          <button
            type="submit"
            disabled={isSubmitting}
            className="min-h-[44px] px-5 py-2 rounded-xl bg-[#258653] hover:bg-[#1E6E44] disabled:opacity-50 text-xs font-bold text-white transition-colors cursor-pointer"
          >
            {isSubmitting ? 'Guardando...' : isEditing ? 'Guardar cambios' : 'Registrar cliente'}
          </button>
        </SheetFooter>
      </form>
    </Sheet>
  )
}
