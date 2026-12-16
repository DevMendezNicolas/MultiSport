import React, { useState } from 'react'
import { DollarSign } from 'lucide-react'
import { toast } from 'sonner'
import { Sheet, SheetBody, SheetFooter, SheetHeader } from '@/components/ui/sheet'
import { NumericInput } from '@/components/ui/numeric-input'
import { cn } from '@/lib/utils'
import { extractTournamentError } from '../api/tournamentsApi'
import { useRecordTournamentPayment } from '../hooks/useTournaments'
import type {
  ChargeConcept,
  TeamAccountSummaryResponse,
  TournamentPaymentMethod,
  TournamentPaymentType,
} from '../types'
import {
  formatMoneyArs,
  PAYMENT_METHOD_LABELS,
} from '../utils/tournamentLabels'

interface TournamentPaymentSheetProps {
  isOpen: boolean
  tournamentId: string
  teamAccount: TeamAccountSummaryResponse | null
  defaultConcept?: ChargeConcept
  defaultMatchId?: string | null
  onClose: () => void
}

const TournamentPaymentForm: React.FC<{
  tournamentId: string
  teamAccount: TeamAccountSummaryResponse
  defaultConcept: ChargeConcept
  defaultMatchId: string | null
  onClose: () => void
}> = ({ tournamentId, teamAccount, defaultConcept, defaultMatchId, onClose }) => {
  const [chargeConcept, setChargeConcept] = useState<ChargeConcept>(defaultConcept)
  const [matchId, setMatchId] = useState<string>(
    defaultMatchId ?? teamAccount.matchFees.find((m) => m.balance > 0)?.matchId ?? teamAccount.matchFees[0]?.matchId ?? ''
  )
  const [paymentType, setPaymentType] = useState<TournamentPaymentType>('payment')
  const [paymentMethod, setPaymentMethod] = useState<TournamentPaymentMethod>('cash')

  const initialSuggested =
    defaultConcept === 'registration'
      ? Math.max(0, teamAccount.registrationFee - teamAccount.registrationPaid)
      : Math.max(
          0,
          teamAccount.matchFees.find((m) => m.matchId === (defaultMatchId ?? matchId))?.balance ?? 0
        )

  const [amountInput, setAmountInput] = useState<number>(initialSuggested)
  const [notes, setNotes] = useState('')
  const [errorMessage, setErrorMessage] = useState<string | null>(null)

  const paymentMutation = useRecordTournamentPayment(tournamentId)

  const handleConceptChange = (next: ChargeConcept) => {
    setChargeConcept(next)
    if (next === 'registration') {
      setAmountInput(Math.max(0, teamAccount.registrationFee - teamAccount.registrationPaid))
    } else {
      const targetMatch = teamAccount.matchFees.find((m) => m.matchId === matchId) ?? teamAccount.matchFees[0]
      if (targetMatch) {
        setMatchId(targetMatch.matchId)
        setAmountInput(Math.max(0, targetMatch.balance))
      }
    }
  }

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    setErrorMessage(null)

    if (amountInput <= 0) {
      setErrorMessage('Ingresá un monto mayor a cero.')
      return
    }

    if (chargeConcept === 'match_fee' && !matchId) {
      setErrorMessage('Seleccioná el partido al cual imputar el movimiento.')
      return
    }

    const signedAmount = paymentType === 'refund' ? -Math.abs(amountInput) : Math.abs(amountInput)

    try {
      await paymentMutation.mutateAsync({
        teamId: teamAccount.teamId,
        payload: {
          matchId: chargeConcept === 'match_fee' ? matchId : null,
          chargeConcept,
          paymentType,
          paymentMethod,
          amount: signedAmount,
          receiptUrl: null,
          notes: notes.trim() || null,
        },
      })
      toast.success(
        paymentType === 'refund'
          ? 'Reembolso registrado en el libro contable.'
          : 'Pago registrado y cuenta corriente actualizada.'
      )
      onClose()
    } catch (error) {
      setErrorMessage(extractTournamentError(error, 'No se pudo registrar el movimiento.').message)
    }
  }

  return (
    <form onSubmit={handleSubmit} className="flex flex-col h-full">
      <SheetHeader onClose={onClose}>
        <div className="flex items-center gap-3">
          <div className="h-10 w-10 rounded-xl bg-[#22242B] border border-[#31343E] flex items-center justify-center text-[#258653]">
            <DollarSign className="h-5 w-5" strokeWidth={1.75} />
          </div>
          <div className="min-w-0">
            <h2 className="text-lg font-headline font-bold text-[#F2F3F5] truncate">
              Registrar Movimiento
            </h2>
            <p className="text-sm text-[#9497A1] truncate">
              {teamAccount.teamName} · Saldo actual: {formatMoneyArs(teamAccount.totalBalance)}
            </p>
          </div>
        </div>
      </SheetHeader>

      <SheetBody className="space-y-4">
        {errorMessage && (
          <div className="p-3.5 rounded-xl bg-red-950/30 border border-red-500/40 text-sm text-red-300">
            {errorMessage}
          </div>
        )}

        <div>
          <label className="block text-sm font-semibold text-[#9497A1] mb-1.5">Concepto</label>
          <div className="grid grid-cols-2 gap-2">
            <button
              type="button"
              onClick={() => handleConceptChange('registration')}
              className={cn(
                'min-h-[44px] rounded-xl border text-sm font-bold cursor-pointer transition-colors',
                chargeConcept === 'registration'
                  ? 'border-[#258653] bg-[#258653]/20 text-white'
                  : 'border-[#31343E] bg-[#22242B] text-[#9497A1]'
              )}
            >
              Inscripción ({formatMoneyArs(Math.max(0, teamAccount.registrationFee - teamAccount.registrationPaid))})
            </button>
            <button
              type="button"
              onClick={() => handleConceptChange('match_fee')}
              disabled={teamAccount.matchFees.length === 0}
              className={cn(
                'min-h-[44px] rounded-xl border text-sm font-bold cursor-pointer transition-colors disabled:opacity-40',
                chargeConcept === 'match_fee'
                  ? 'border-[#258653] bg-[#258653]/20 text-white'
                  : 'border-[#31343E] bg-[#22242B] text-[#9497A1]'
              )}
            >
              Canon de partido
            </button>
          </div>
        </div>

        {chargeConcept === 'match_fee' && (
          <div>
            <label className="block text-sm font-semibold text-[#9497A1] mb-1.5">Partido</label>
            <select
              value={matchId}
              onChange={(e) => {
                setMatchId(e.target.value)
                const found = teamAccount.matchFees.find((m) => m.matchId === e.target.value)
                if (found) setAmountInput(Math.max(0, found.balance))
              }}
              className="w-full text-base sm:text-sm rounded-xl border border-[#31343E] bg-[#22242B] px-3 py-2.5 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
            >
              {teamAccount.matchFees.map((mf) => (
                <option key={mf.matchId} value={mf.matchId}>
                  {mf.roundLabel} vs {mf.opponentName} (Saldo: {formatMoneyArs(mf.balance)})
                </option>
              ))}
            </select>
          </div>
        )}

        <div>
          <label className="block text-sm font-semibold text-[#9497A1] mb-1.5">Tipo de registro (inmutable)</label>
          <div className="grid grid-cols-3 gap-2">
            {(
              [
                { id: 'payment', label: 'Cobro' },
                { id: 'adjustment', label: 'Ajuste +' },
                { id: 'refund', label: 'Reembolso -' },
              ] as const
            ).map((opt) => (
              <button
                key={opt.id}
                type="button"
                onClick={() => setPaymentType(opt.id)}
                className={cn(
                  'min-h-[44px] rounded-xl border text-sm font-bold cursor-pointer transition-colors',
                  paymentType === opt.id
                    ? opt.id === 'refund'
                      ? 'border-red-500 bg-red-950/40 text-red-200'
                      : 'border-[#258653] bg-[#258653]/20 text-white'
                    : 'border-[#31343E] bg-[#22242B] text-[#9497A1]'
                )}
              >
                {opt.label}
              </button>
            ))}
          </div>
        </div>

        <div>
          <label className="block text-sm font-semibold text-[#9497A1] mb-1.5">Monto (ARS)</label>
          <NumericInput
            min={0}
            value={amountInput}
            onChange={(val) => setAmountInput(Math.max(0, val))}
            className="w-full text-base font-mono font-bold rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
          />
          {paymentType === 'refund' && (
            <p className="text-sm text-red-300 mt-1">
              Se asentará como asiento negativo ({formatMoneyArs(-amountInput)}) respetando la inmutabilidad contable.
            </p>
          )}
        </div>

        <div>
          <label className="block text-sm font-semibold text-[#9497A1] mb-1.5">Medio de pago</label>
          <div className="grid grid-cols-2 gap-2">
            {(Object.keys(PAYMENT_METHOD_LABELS) as TournamentPaymentMethod[]).map((method) => (
              <button
                key={method}
                type="button"
                onClick={() => setPaymentMethod(method)}
                className={cn(
                  'min-h-[44px] rounded-xl border text-sm font-bold cursor-pointer transition-colors',
                  paymentMethod === method
                    ? 'border-[#258653] bg-[#258653]/20 text-white'
                    : 'border-[#31343E] bg-[#22242B] text-[#9497A1]'
                )}
              >
                {PAYMENT_METHOD_LABELS[method]}
              </button>
            ))}
          </div>
        </div>

        <div>
          <label className="block text-sm font-semibold text-[#9497A1] mb-1.5">Nota / Comprobante</label>
          <input
            type="text"
            maxLength={255}
            value={notes}
            onChange={(e) => setNotes(e.target.value)}
            placeholder="Ej: Transferencia recibida del delegado"
            className="w-full text-base sm:text-sm rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
          />
        </div>
      </SheetBody>

      <SheetFooter>
        <button
          type="button"
          onClick={onClose}
          disabled={paymentMutation.isPending}
          className="min-h-[44px] px-4 rounded-xl border border-[#31343E] bg-[#22242B] text-sm font-bold text-[#9497A1] hover:text-white cursor-pointer"
        >
          Cancelar
        </button>
        <button
          type="submit"
          disabled={paymentMutation.isPending}
          className={cn(
            'min-h-[44px] px-5 rounded-xl text-white text-sm font-bold disabled:opacity-50 cursor-pointer',
            paymentType === 'refund' ? 'bg-red-600 hover:bg-red-700' : 'bg-[#258653] hover:bg-[#1E6E44]'
          )}
        >
          {paymentMutation.isPending ? 'Registrando...' : 'Confirmar movimiento'}
        </button>
      </SheetFooter>
    </form>
  )
}

export const TournamentPaymentSheet: React.FC<TournamentPaymentSheetProps> = ({
  isOpen,
  tournamentId,
  teamAccount,
  defaultConcept = 'registration',
  defaultMatchId = null,
  onClose,
}) => (
  <Sheet isOpen={isOpen} onClose={onClose} side="right">
    {isOpen && teamAccount && (
      <TournamentPaymentForm
        key={`${teamAccount.teamId}-${defaultConcept}-${defaultMatchId ?? 'reg'}`}
        tournamentId={tournamentId}
        teamAccount={teamAccount}
        defaultConcept={defaultConcept}
        defaultMatchId={defaultMatchId}
        onClose={onClose}
      />
    )}
  </Sheet>
)
