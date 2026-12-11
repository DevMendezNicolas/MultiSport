import React, { useState } from 'react'
import { Building2, Check, Plus, Search, User, X } from 'lucide-react'
import { cn } from '@/lib/utils'
import {
  useCreateCustomer,
  useCustomerDetail,
  useCustomersList,
  type CustomerType,
} from '@/features/customers'

interface InlineCustomerSelectorProps {
  selectedCustomerId: string
  onSelectCustomer: (customerId: string) => void
}

export const InlineCustomerSelector: React.FC<InlineCustomerSelectorProps> = ({
  selectedCustomerId,
  onSelectCustomer,
}) => {
  const [searchQuery, setSearchQuery] = useState('')
  const [showInlineCreate, setShowInlineCreate] = useState(false)

  // Campos de creación inline (sin salir del flujo ni abrir modales)
  const [newType, setNewType] = useState<CustomerType>('individual')
  const [newName, setNewName] = useState('')
  const [newDoc, setNewDoc] = useState('')
  const [newPhone, setNewPhone] = useState('')
  const [newEmail, setNewEmail] = useState('')
  const [inlineError, setInlineError] = useState<string | null>(null)

  const { data: selectedCustomer } = useCustomerDetail(selectedCustomerId || undefined)
  const { data: searchResults, isLoading: isSearching } = useCustomersList({
    query: searchQuery,
    isActive: true,
    page: 1,
    pageSize: 8,
  })
  const createCustomerMutation = useCreateCustomer()

  const handleCreateInlineCustomer = async () => {
    setInlineError(null)
    if (!newName.trim()) {
      setInlineError('Ingresá el nombre o razón social del cliente.')
      return
    }
    if (!newPhone.trim()) {
      setInlineError('Ingresá el teléfono de contacto.')
      return
    }
    const cleanedDoc = newDoc.replace(/[.\-/\s]/g, '')
    if (cleanedDoc.length > 0 && !/^[0-9]{7,15}$/.test(cleanedDoc)) {
      setInlineError('El DNI o CUIT debe tener entre 7 y 15 dígitos numéricos.')
      return
    }

    try {
      const created = await createCustomerMutation.mutateAsync({
        customerType: newType,
        name: newName.trim(),
        documentNumber: cleanedDoc || null,
        phone: newPhone.trim(),
        email: newEmail.trim() || null,
        notes: null,
      })

      onSelectCustomer(created.id)
      setShowInlineCreate(false)
      setSearchQuery('')
      setNewName('')
      setNewDoc('')
      setNewPhone('')
      setNewEmail('')
    } catch {
      // El toast de error ya lo dispara el hook
    }
  }

  return (
    <div className="space-y-3">
      <div className="flex items-center justify-between gap-2">
        <label className="text-xs font-bold text-[#9497A1]">Cliente responsable *</label>
        <button
          type="button"
          onClick={() => {
            setShowInlineCreate((v) => !v)
            setInlineError(null)
          }}
          className="min-h-[36px] px-3 rounded-lg bg-[#17181C] border border-[#31343E] hover:border-[#258653] text-xs font-bold text-[#4ADE80] inline-flex items-center gap-1.5 transition-colors cursor-pointer"
        >
          {showInlineCreate ? (
            <>
              <X className="h-3.5 w-3.5" strokeWidth={2} />
              <span>Cancelar alta rápida</span>
            </>
          ) : (
            <>
              <Plus className="h-3.5 w-3.5" strokeWidth={2} />
              <span>Nuevo cliente aquí</span>
            </>
          )}
        </button>
      </div>

      {/* Cliente seleccionado actualmente */}
      {selectedCustomer && !showInlineCreate && (
        <div className="p-3.5 rounded-xl bg-[#258653]/15 border border-[#258653]/50 flex items-center justify-between gap-3">
          <div className="flex items-center gap-3 min-w-0">
            <div className="h-9 w-9 rounded-lg bg-[#258653] text-white flex items-center justify-center shrink-0">
              {selectedCustomer.customerType === 'organization' ? (
                <Building2 className="h-4 w-4" strokeWidth={1.75} />
              ) : (
                <User className="h-4 w-4" strokeWidth={1.75} />
              )}
            </div>
            <div className="min-w-0">
              <p className="text-sm font-bold text-white truncate">{selectedCustomer.name}</p>
              <p className="text-xs text-[#A7B9A5] truncate">
                {selectedCustomer.phone}
                {selectedCustomer.documentNumber ? ` · Doc: ${selectedCustomer.documentNumber}` : ''}
                {selectedCustomer.email ? ` · ${selectedCustomer.email}` : ''}
              </p>
            </div>
          </div>
          <button
            type="button"
            onClick={() => onSelectCustomer('')}
            className="min-h-[36px] px-3 rounded-lg bg-[#17181C] border border-[#31343E] text-xs font-semibold text-[#F2F3F5] hover:border-white/40 cursor-pointer shrink-0"
          >
            Cambiar
          </button>
        </div>
      )}

      {/* Formulario de alta inline de cliente */}
      {showInlineCreate && (
        <div className="p-4 rounded-xl bg-[#17181C] border border-[#258653]/60 space-y-3">
          <div className="grid grid-cols-2 gap-2">
            <button
              type="button"
              onClick={() => setNewType('individual')}
              className={cn(
                'min-h-[40px] rounded-lg border text-xs font-bold flex items-center justify-center gap-1.5 cursor-pointer',
                newType === 'individual'
                  ? 'bg-[#258653] border-[#258653] text-white'
                  : 'bg-[#22242B] border-[#31343E] text-[#9497A1]'
              )}
            >
              <User className="h-3.5 w-3.5" strokeWidth={1.75} />
              <span>Persona</span>
            </button>
            <button
              type="button"
              onClick={() => setNewType('organization')}
              className={cn(
                'min-h-[40px] rounded-lg border text-xs font-bold flex items-center justify-center gap-1.5 cursor-pointer',
                newType === 'organization'
                  ? 'bg-[#258653] border-[#258653] text-white'
                  : 'bg-[#22242B] border-[#31343E] text-[#9497A1]'
              )}
            >
              <Building2 className="h-3.5 w-3.5" strokeWidth={1.75} />
              <span>Organización</span>
            </button>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <input
              type="text"
              value={newName}
              onChange={(e) => setNewName(e.target.value)}
              placeholder={newType === 'organization' ? 'Razón social *' : 'Nombre completo *'}
              className="min-h-[44px] px-3 py-2 rounded-lg bg-[#22242B] border border-[#31343E] text-base sm:text-sm text-[#F2F3F5] outline-none focus:border-[#258653]"
            />
            <input
              type="tel"
              value={newPhone}
              onChange={(e) => setNewPhone(e.target.value)}
              placeholder="Teléfono *"
              className="min-h-[44px] px-3 py-2 rounded-lg bg-[#22242B] border border-[#31343E] text-base sm:text-sm text-[#F2F3F5] outline-none focus:border-[#258653]"
            />
            <input
              type="text"
              inputMode="numeric"
              value={newDoc}
              onChange={(e) => setNewDoc(e.target.value)}
              placeholder={newType === 'organization' ? 'CUIT (opcional)' : 'DNI (opcional)'}
              className="min-h-[44px] px-3 py-2 rounded-lg bg-[#22242B] border border-[#31343E] text-base sm:text-sm text-[#F2F3F5] outline-none focus:border-[#258653]"
            />
            <input
              type="email"
              value={newEmail}
              onChange={(e) => setNewEmail(e.target.value)}
              placeholder="Email (opcional)"
              className="min-h-[44px] px-3 py-2 rounded-lg bg-[#22242B] border border-[#31343E] text-base sm:text-sm text-[#F2F3F5] outline-none focus:border-[#258653]"
            />
          </div>

          {inlineError && (
            <p className="text-xs font-semibold text-red-400">{inlineError}</p>
          )}

          <div className="flex justify-end">
            <button
              type="button"
              disabled={createCustomerMutation.isPending}
              onClick={handleCreateInlineCustomer}
              className="min-h-[42px] px-4 py-2 rounded-xl bg-[#258653] hover:bg-[#1E6E44] disabled:opacity-50 text-xs font-bold text-white cursor-pointer"
            >
              {createCustomerMutation.isPending ? 'Creando...' : 'Crear y seleccionar cliente'}
            </button>
          </div>
        </div>
      )}

      {/* Buscador de clientes existentes */}
      {!selectedCustomerId && !showInlineCreate && (
        <div className="space-y-2">
          <div className="relative">
            <Search
              className="h-4 w-4 text-[#9497A1] absolute left-3.5 top-1/2 -translate-y-1/2 pointer-events-none"
              strokeWidth={1.75}
            />
            <input
              type="text"
              value={searchQuery}
              onChange={(e) => setSearchQuery(e.target.value)}
              placeholder="Buscar cliente por nombre, teléfono o DNI/CUIT..."
              className="w-full min-h-[44px] pl-10 pr-4 py-2 rounded-xl bg-[#17181C] border border-[#31343E] text-base sm:text-sm text-[#F2F3F5] outline-none focus:border-[#258653]"
            />
          </div>

          <div className="max-h-52 overflow-y-auto rounded-xl border border-[#31343E] bg-[#17181C] divide-y divide-[#31343E]/60">
            {isSearching ? (
              <p className="p-3 text-xs text-[#9497A1]">Buscando clientes...</p>
            ) : !searchResults || searchResults.items.length === 0 ? (
              <p className="p-3 text-xs text-[#9497A1]">
                No hay clientes que coincidan. Usá el botón «Nuevo cliente aquí» para registrarlo sin perder este formulario.
              </p>
            ) : (
              searchResults.items.map((c) => (
                <button
                  key={c.id}
                  type="button"
                  onClick={() => onSelectCustomer(c.id)}
                  className="w-full px-3.5 py-2.5 text-left hover:bg-[#22242B] flex items-center justify-between gap-2 transition-colors cursor-pointer"
                >
                  <div className="min-w-0">
                    <p className="text-xs font-bold text-[#F2F3F5] truncate">{c.name}</p>
                    <p className="text-[11px] text-[#9497A1] truncate">
                      {c.phone}
                      {c.documentNumber ? ` · ${c.documentNumber}` : ''}
                    </p>
                  </div>
                  <Check className="h-4 w-4 text-[#258653] opacity-0 group-hover:opacity-100 shrink-0" />
                </button>
              ))
            )}
          </div>
        </div>
      )}
    </div>
  )
}
