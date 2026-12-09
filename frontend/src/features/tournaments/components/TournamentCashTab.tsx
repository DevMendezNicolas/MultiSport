import React, { useState } from 'react'
import { ChevronDown, ChevronUp, DollarSign } from 'lucide-react'
import { Skeleton } from '@/components/ui/skeleton'
import { cn } from '@/lib/utils'
import type {
  ChargeConcept,
  TeamAccountSummaryResponse,
  TournamentLedgerResponse,
} from '../types'
import {
  CHARGE_CONCEPT_LABELS,
  formatMoneyArs,
  formatShortDate,
  PAYMENT_METHOD_LABELS,
  PAYMENT_STATUS_LABELS,
  PAYMENT_TYPE_LABELS,
  utcIsoToComplexLocalParts,
} from '../utils/tournamentLabels'

interface TournamentCashTabProps {
  ledger: TournamentLedgerResponse | undefined
  isLoading: boolean
  onOpenPayment: (account: TeamAccountSummaryResponse, concept: ChargeConcept, matchId: string | null) => void
}

export const TournamentCashTab: React.FC<TournamentCashTabProps> = ({
  ledger,
  isLoading,
  onOpenPayment,
}) => {
  const [expandedTeamId, setExpandedTeamId] = useState<string | null>(null)

  if (isLoading || !ledger) {
    return (
      <div className="space-y-4">
        <div className="grid grid-cols-1 sm:grid-cols-3 gap-4">
          <Skeleton className="h-24 rounded-2xl bg-[#22242B]" />
          <Skeleton className="h-24 rounded-2xl bg-[#22242B]" />
          <Skeleton className="h-24 rounded-2xl bg-[#22242B]" />
        </div>
        <Skeleton className="h-60 rounded-2xl bg-[#22242B]" />
      </div>
    )
  }

  return (
    <div className="space-y-6">
      {/* KPIs */}
      <div className="grid grid-cols-1 sm:grid-cols-3 gap-4">
        <div className="rounded-2xl border border-[#31343E] bg-[#16181D] p-5">
          <span className="text-xs font-semibold text-[#9497A1]">Total a cobrar</span>
          <p className="text-2xl font-mono font-black text-[#F2F3F5] mt-1">
            {formatMoneyArs(ledger.totalExpected)}
          </p>
        </div>
        <div className="rounded-2xl border border-[#258653]/40 bg-[#16181D] p-5">
          <span className="text-xs font-semibold text-[#A7B9A5]">Recaudado neto</span>
          <p className="text-2xl font-mono font-black text-[#4ADE80] mt-1">
            {formatMoneyArs(ledger.totalCollected)}
          </p>
        </div>
        <div className="rounded-2xl border border-[#31343E] bg-[#16181D] p-5">
          <span className="text-xs font-semibold text-[#9497A1]">Saldo pendiente</span>
          <p className="text-2xl font-mono font-black text-[#F2F3F5] mt-1">
            {formatMoneyArs(ledger.totalPending)}
          </p>
        </div>
      </div>

      {/* Cuenta corriente por equipo */}
      <section className="rounded-2xl border border-[#31343E] bg-[#16181D] overflow-hidden">
        <div className="px-5 py-3.5 bg-[#111215] border-b border-[#31343E]">
          <h3 className="text-sm font-headline font-bold text-[#F2F3F5]">Cuenta Corriente por Equipo</h3>
        </div>
        {ledger.teams.length === 0 ? (
          <p className="p-6 text-xs text-[#9497A1]">Inscribí equipos para gestionar inscripciones y cánones por partido.</p>
        ) : (
          <div className="divide-y divide-[#31343E]/60">
            {ledger.teams.map((account) => {
              const isExpanded = expandedTeamId === account.teamId
              return (
                <div key={account.teamId} className="px-5 py-4 space-y-3">
                  <div className="flex flex-col md:flex-row md:items-center justify-between gap-3">
                    <div>
                      <p className="text-sm font-bold text-[#F2F3F5]">{account.teamName}</p>
                      <p className="text-xs text-[#9497A1] mt-0.5 font-mono">
                        Inscripción: {formatMoneyArs(account.registrationPaid)} / {formatMoneyArs(account.registrationFee)} (
                        {PAYMENT_STATUS_LABELS[account.registrationPaymentStatus]}) · Partidos:{' '}
                        {formatMoneyArs(account.matchFeesPaid)} / {formatMoneyArs(account.matchFeesExpected)}
                      </p>
                    </div>
                    <div className="flex flex-wrap items-center gap-2">
                      <span
                        className={cn(
                          'text-sm font-mono font-black mr-2',
                          account.totalBalance > 0 ? 'text-amber-300' : 'text-[#4ADE80]'
                        )}
                      >
                        Saldo: {formatMoneyArs(account.totalBalance)}
                      </span>
                      {account.matchFees.length > 0 && (
                        <button
                          type="button"
                          onClick={() => setExpandedTeamId(isExpanded ? null : account.teamId)}
                          className="min-h-[40px] px-3 rounded-lg bg-[#22242B] border border-[#31343E] text-xs font-semibold text-[#F2F3F5] inline-flex items-center gap-1 cursor-pointer"
                        >
                          <span>Partidos ({account.matchFees.length})</span>
                          {isExpanded ? <ChevronUp className="h-3.5 w-3.5" /> : <ChevronDown className="h-3.5 w-3.5" />}
                        </button>
                      )}
                      <button
                        type="button"
                        onClick={() => onOpenPayment(account, 'registration', null)}
                        className="min-h-[40px] px-3.5 rounded-lg bg-[#258653] hover:bg-[#1E6E44] text-white text-xs font-bold inline-flex items-center gap-1 cursor-pointer"
                      >
                        <DollarSign className="h-3.5 w-3.5" />
                        <span>Registrar pago</span>
                      </button>
                    </div>
                  </div>

                  {isExpanded && (
                    <div className="overflow-x-auto pt-2 border-t border-[#31343E]">
                      <table className="w-full text-xs text-left min-w-[480px]">
                        <thead>
                          <tr className="text-[#9497A1] border-b border-[#31343E]">
                            <th className="py-1.5 pr-2">Fecha</th>
                            <th className="py-1.5 px-2">Rival</th>
                            <th className="py-1.5 px-2 text-right">Canon</th>
                            <th className="py-1.5 px-2 text-right">Pagado</th>
                            <th className="py-1.5 px-2 text-right">Saldo</th>
                            <th className="py-1.5 pl-2 text-right">Acción</th>
                          </tr>
                        </thead>
                        <tbody className="divide-y divide-[#31343E]/40">
                          {account.matchFees.map((mf) => (
                            <tr key={mf.matchId}>
                              <td className="py-2 pr-2 font-medium text-[#F2F3F5]">{mf.roundLabel}</td>
                              <td className="py-2 px-2 text-[#9497A1]">{mf.opponentName}</td>
                              <td className="py-2 px-2 text-right font-mono">{formatMoneyArs(mf.expectedFee)}</td>
                              <td className="py-2 px-2 text-right font-mono text-[#4ADE80]">
                                {formatMoneyArs(mf.paidAmount)}
                              </td>
                              <td className="py-2 px-2 text-right font-mono font-bold">{formatMoneyArs(mf.balance)}</td>
                              <td className="py-2 pl-2 text-right">
                                <button
                                  type="button"
                                  onClick={() => onOpenPayment(account, 'match_fee', mf.matchId)}
                                  className="px-2.5 py-1 rounded-md bg-[#22242B] border border-[#31343E] hover:border-[#258653] text-xs font-semibold text-[#F2F3F5] cursor-pointer"
                                >
                                  Cobrar
                                </button>
                              </td>
                            </tr>
                          ))}
                        </tbody>
                      </table>
                    </div>
                  )}
                </div>
              )
            })}
          </div>
        )}
      </section>

      {/* Libro inmutable de movimientos */}
      <section className="rounded-2xl border border-[#31343E] bg-[#16181D] overflow-hidden">
        <div className="px-5 py-3.5 bg-[#111215] border-b border-[#31343E]">
          <h3 className="text-sm font-headline font-bold text-[#F2F3F5]">Historial de Movimientos (Solo lectura)</h3>
        </div>
        {ledger.payments.length === 0 ? (
          <p className="p-6 text-xs text-[#9497A1]">Sin movimientos financieros registrados todavía.</p>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-xs text-left min-w-[600px]">
              <thead>
                <tr className="text-[#9497A1] border-b border-[#31343E]">
                  <th className="py-2.5 pl-5 pr-2">Fecha</th>
                  <th className="py-2.5 px-2">Equipo</th>
                  <th className="py-2.5 px-2">Concepto</th>
                  <th className="py-2.5 px-2">Tipo / Medio</th>
                  <th className="py-2.5 px-2">Nota</th>
                  <th className="py-2.5 pl-2 pr-5 text-right">Monto</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-[#31343E]/40">
                {ledger.payments.map((p) => {
                  const local = utcIsoToComplexLocalParts(p.createdAt)
                  return (
                    <tr key={p.id}>
                      <td className="py-2.5 pl-5 pr-2 font-mono text-[#9497A1]">
                        {formatShortDate(local.dateStr)} {local.timeStr}
                      </td>
                      <td className="py-2.5 px-2 font-bold text-[#F2F3F5]">{p.teamName}</td>
                      <td className="py-2.5 px-2 text-[#9497A1]">{CHARGE_CONCEPT_LABELS[p.chargeConcept]}</td>
                      <td className="py-2.5 px-2 text-[#9497A1]">
                        {PAYMENT_TYPE_LABELS[p.paymentType]} · {PAYMENT_METHOD_LABELS[p.paymentMethod]}
                      </td>
                      <td className="py-2.5 px-2 text-[#9497A1] max-w-[200px] truncate">{p.notes ?? '-'}</td>
                      <td
                        className={cn(
                          'py-2.5 pl-2 pr-5 text-right font-mono font-bold',
                          p.amount < 0 ? 'text-red-400' : 'text-[#4ADE80]'
                        )}
                      >
                        {formatMoneyArs(p.amount)}
                      </td>
                    </tr>
                  )
                })}
              </tbody>
            </table>
          </div>
        )}
      </section>
    </div>
  )
}
