import React, { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { useMutation } from '@tanstack/react-query'
import { isAxiosError } from 'axios'
import {
  AlertCircle,
  CheckCircle2,
  Circle,
  Eye,
  EyeOff,
  KeyRound,
  Lock,
  LogOut,
  ShieldCheck,
} from 'lucide-react'
import { toast } from 'sonner'
import { cn } from '@/lib/utils'
import { useAuth } from '../hooks/useAuth'
import type { ChangePasswordPayload, ProblemDetails } from '../types'

interface PasswordRuleStatus {
  id: string
  label: string
  satisfied: boolean
}

function extractErrorMessage(error: unknown): string {
  if (isAxiosError<ProblemDetails>(error)) {
    const status = error.response?.status
    if (status === 429) {
      return 'Demasiados intentos en poco tiempo. Esperá unos minutos antes de volver a intentarlo.'
    }
    if (status === 401) {
      return 'Tu sesión venció. Iniciá sesión nuevamente para actualizar tu contraseña.'
    }

    const data = error.response?.data
    if (data?.errors) {
      const firstValidationMessage = Object.values(data.errors).flat().find(Boolean)
      if (firstValidationMessage) {
        return firstValidationMessage
      }
    }
    if (data?.detail) {
      return data.detail
    }
  }

  return 'No se pudo actualizar la contraseña. Verificá los datos e intentá nuevamente.'
}

function getPasswordStrength(password: string, satisfiedCoreCount: number): {
  label: string
  level: 0 | 1 | 2 | 3
  barClass: string
  textClass: string
} {
  if (!password) {
    return {
      label: 'Sin definir',
      level: 0,
      barClass: 'bg-[#31343E]',
      textClass: 'text-[#9497A1]',
    }
  }

  const hasBonusLength = password.length >= 12
  const hasSymbol = /[^A-Za-z0-9]/.test(password)

  if (satisfiedCoreCount === 4 && (hasBonusLength || hasSymbol)) {
    return {
      label: 'Fuerte',
      level: 3,
      barClass: 'bg-[#258653]',
      textClass: 'text-emerald-400',
    }
  }

  if (satisfiedCoreCount >= 3) {
    return {
      label: 'Media',
      level: 2,
      barClass: 'bg-amber-500',
      textClass: 'text-amber-400',
    }
  }

  return {
    label: 'Débil',
    level: 1,
    barClass: 'bg-red-500',
    textClass: 'text-red-400',
  }
}

export const ChangePasswordTab: React.FC = () => {
  const { user, changePassword } = useAuth()
  const navigate = useNavigate()

  const [currentPassword, setCurrentPassword] = useState('')
  const [newPassword, setNewPassword] = useState('')
  const [confirmPassword, setConfirmPassword] = useState('')

  const [showCurrentPassword, setShowCurrentPassword] = useState(false)
  const [showNewPassword, setShowNewPassword] = useState(false)
  const [showConfirmPassword, setShowConfirmPassword] = useState(false)
  const [serverError, setServerError] = useState<string | null>(null)

  const changePasswordMutation = useMutation({
    mutationFn: (payload: ChangePasswordPayload) => changePassword(payload),
    onSuccess: () => {
      setCurrentPassword('')
      setNewPassword('')
      setConfirmPassword('')
      setServerError(null)
      toast.success('Contraseña actualizada correctamente. Iniciá sesión con tu nueva clave.')
      navigate('/login', { replace: true })
    },
    onError: (error: unknown) => {
      const message = extractErrorMessage(error)
      setServerError(message)
      toast.error(message)
    },
  })

  const hasValidLength = newPassword.length >= 8 && newPassword.length <= 128
  const hasUppercase = /[A-Z]/.test(newPassword)
  const hasLowercase = /[a-z]/.test(newPassword)
  const hasDigit = /[0-9]/.test(newPassword)
  const isDifferentFromCurrent =
    newPassword.length > 0 && (currentPassword.length === 0 || newPassword !== currentPassword)
  const isSameAsCurrent = currentPassword.length > 0 && newPassword.length > 0 && newPassword === currentPassword
  const passwordsMatch = confirmPassword.length > 0 && confirmPassword === newPassword
  const confirmMismatch = confirmPassword.length > 0 && confirmPassword !== newPassword

  const coreRulesCount = [hasValidLength, hasUppercase, hasLowercase, hasDigit].filter(Boolean).length
  const strength = getPasswordStrength(newPassword, coreRulesCount)

  const rules: PasswordRuleStatus[] = [
    { id: 'length', label: 'Entre 8 y 128 caracteres', satisfied: hasValidLength },
    { id: 'upper', label: 'Al menos una letra mayúscula (A-Z)', satisfied: hasUppercase },
    { id: 'lower', label: 'Al menos una letra minúscula (a-z)', satisfied: hasLowercase },
    { id: 'digit', label: 'Al menos un número (0-9)', satisfied: hasDigit },
    { id: 'different', label: 'Distinta a tu contraseña actual', satisfied: isDifferentFromCurrent },
    { id: 'match', label: 'Confirmación coincidente', satisfied: passwordsMatch },
  ]

  const canSubmit =
    currentPassword.length > 0 &&
    currentPassword.length <= 128 &&
    hasValidLength &&
    hasUppercase &&
    hasLowercase &&
    hasDigit &&
    !isSameAsCurrent &&
    passwordsMatch &&
    !changePasswordMutation.isPending

  const handleSubmit = (e: React.FormEvent<HTMLFormElement>) => {
    e.preventDefault()
    if (!canSubmit) return

    setServerError(null)
    changePasswordMutation.mutate({
      currentPassword,
      newPassword,
      confirmPassword,
    })
  }

  return (
    <div className="space-y-6">
      {/* Resumen de cuenta y política de cierre de sesiones */}
      <div className="bg-[#1E2027] border border-[#31343E] rounded-2xl p-5 sm:p-6 flex flex-col sm:flex-row sm:items-center justify-between gap-4">
        <div className="flex items-start gap-4">
          <div className="h-12 w-12 rounded-xl bg-[#258653]/15 border border-[#258653]/30 flex items-center justify-center shrink-0">
            <ShieldCheck className="h-6 w-6 text-[#258653]" strokeWidth={2} />
          </div>
          <div className="space-y-1">
            <h3 className="text-base sm:text-lg font-black text-[#F2F3F5] font-headline uppercase tracking-tight">
              Credenciales de acceso
            </h3>
            <p className="text-sm text-[#9497A1] leading-relaxed">
              Cuenta activa:{' '}
              <span className="font-mono font-semibold text-[#F2F3F5] break-all">
                {user?.email || 'Usuario autenticado'}
              </span>
            </p>
          </div>
        </div>

        <div className="flex items-start gap-2.5 rounded-xl bg-[#16181D] border border-[#31343E] px-4 py-3 sm:max-w-sm">
          <LogOut className="h-4 w-4 text-amber-400 shrink-0 mt-0.5" strokeWidth={2} />
          <p className="text-sm text-[#9497A1] leading-snug">
            Al guardar la nueva contraseña se cerrarán todas las sesiones activas en otros dispositivos y deberás volver a iniciar sesión.
          </p>
        </div>
      </div>

      {/* Formulario principal y guía de requisitos en tiempo real */}
      <div className="grid grid-cols-1 lg:grid-cols-12 gap-6 items-start">
        <form
          onSubmit={handleSubmit}
          className="lg:col-span-7 bg-[#1E2027] border border-[#31343E] rounded-2xl p-5 sm:p-6 space-y-5"
          noValidate
        >
          <div className="border-b border-[#31343E] pb-3">
            <h4 className="text-sm font-mono font-bold uppercase tracking-wider text-[#F2F3F5] flex items-center gap-2">
              <KeyRound className="h-4 w-4 text-[#258653]" strokeWidth={2} />
              <span>Cambiar contraseña</span>
            </h4>
          </div>

          {serverError && (
            <div
              role="alert"
              className="flex items-start gap-3 rounded-xl bg-red-950/30 border border-red-900/50 px-4 py-3 text-sm text-red-300"
            >
              <AlertCircle className="h-5 w-5 text-red-400 shrink-0 mt-0.5" strokeWidth={2} />
              <span>{serverError}</span>
            </div>
          )}

          {/* Contraseña actual */}
          <div className="space-y-1.5">
            <label
              htmlFor="current-password"
              className="text-sm font-mono uppercase font-bold text-[#9497A1] flex items-center gap-1.5"
            >
              <Lock className="h-3.5 w-3.5 text-[#258653]" strokeWidth={2} />
              <span>Contraseña actual</span>
            </label>
            <div className="relative">
              <input
                id="current-password"
                name="currentPassword"
                type={showCurrentPassword ? 'text' : 'password'}
                autoComplete="current-password"
                maxLength={128}
                required
                value={currentPassword}
                onChange={(e) => {
                  setCurrentPassword(e.target.value)
                  if (serverError) setServerError(null)
                }}
                placeholder="Ingresá tu contraseña actual"
                className="w-full min-h-[44px] bg-[#16181D] border border-[#31343E] rounded-xl pl-4 pr-12 py-2.5 text-base sm:text-sm text-[#F2F3F5] placeholder:text-[#6E727E] focus:outline-hidden focus:border-[#258653] transition-colors"
              />
              <button
                type="button"
                onClick={() => setShowCurrentPassword((prev) => !prev)}
                aria-label={showCurrentPassword ? 'Ocultar contraseña actual' : 'Mostrar contraseña actual'}
                className="absolute right-1 top-1/2 -translate-y-1/2 h-11 w-11 flex items-center justify-center rounded-lg text-[#9497A1] hover:text-[#F2F3F5] transition-colors cursor-pointer"
              >
                {showCurrentPassword ? (
                  <EyeOff className="h-4 w-4" strokeWidth={2} />
                ) : (
                  <Eye className="h-4 w-4" strokeWidth={2} />
                )}
              </button>
            </div>
          </div>

          {/* Nueva contraseña */}
          <div className="space-y-1.5">
            <label
              htmlFor="new-password"
              className="text-sm font-mono uppercase font-bold text-[#9497A1] flex items-center gap-1.5"
            >
              <KeyRound className="h-3.5 w-3.5 text-[#258653]" strokeWidth={2} />
              <span>Nueva contraseña</span>
            </label>
            <div className="relative">
              <input
                id="new-password"
                name="newPassword"
                type={showNewPassword ? 'text' : 'password'}
                autoComplete="new-password"
                maxLength={128}
                required
                value={newPassword}
                onChange={(e) => {
                  setNewPassword(e.target.value)
                  if (serverError) setServerError(null)
                }}
                placeholder="Ingresá una nueva contraseña segura"
                className={cn(
                  'w-full min-h-[44px] bg-[#16181D] border rounded-xl pl-4 pr-12 py-2.5 text-base sm:text-sm text-[#F2F3F5] placeholder:text-[#6E727E] focus:outline-hidden transition-colors',
                  isSameAsCurrent
                    ? 'border-red-500/70 focus:border-red-500'
                    : 'border-[#31343E] focus:border-[#258653]'
                )}
              />
              <button
                type="button"
                onClick={() => setShowNewPassword((prev) => !prev)}
                aria-label={showNewPassword ? 'Ocultar nueva contraseña' : 'Mostrar nueva contraseña'}
                className="absolute right-1 top-1/2 -translate-y-1/2 h-11 w-11 flex items-center justify-center rounded-lg text-[#9497A1] hover:text-[#F2F3F5] transition-colors cursor-pointer"
              >
                {showNewPassword ? (
                  <EyeOff className="h-4 w-4" strokeWidth={2} />
                ) : (
                  <Eye className="h-4 w-4" strokeWidth={2} />
                )}
              </button>
            </div>
            {isSameAsCurrent && (
              <p className="text-sm text-red-400">
                La nueva contraseña debe ser distinta a la contraseña actual.
              </p>
            )}
          </div>

          {/* Confirmar nueva contraseña */}
          <div className="space-y-1.5">
            <label
              htmlFor="confirm-password"
              className="text-sm font-mono uppercase font-bold text-[#9497A1] flex items-center gap-1.5"
            >
              <ShieldCheck className="h-3.5 w-3.5 text-[#258653]" strokeWidth={2} />
              <span>Confirmar nueva contraseña</span>
            </label>
            <div className="relative">
              <input
                id="confirm-password"
                name="confirmPassword"
                type={showConfirmPassword ? 'text' : 'password'}
                autoComplete="new-password"
                maxLength={128}
                required
                value={confirmPassword}
                onChange={(e) => {
                  setConfirmPassword(e.target.value)
                  if (serverError) setServerError(null)
                }}
                placeholder="Repetí la nueva contraseña"
                className={cn(
                  'w-full min-h-[44px] bg-[#16181D] border rounded-xl pl-4 pr-12 py-2.5 text-base sm:text-sm text-[#F2F3F5] placeholder:text-[#6E727E] focus:outline-hidden transition-colors',
                  confirmMismatch
                    ? 'border-red-500/70 focus:border-red-500'
                    : 'border-[#31343E] focus:border-[#258653]'
                )}
              />
              <button
                type="button"
                onClick={() => setShowConfirmPassword((prev) => !prev)}
                aria-label={showConfirmPassword ? 'Ocultar confirmación de contraseña' : 'Mostrar confirmación de contraseña'}
                className="absolute right-1 top-1/2 -translate-y-1/2 h-11 w-11 flex items-center justify-center rounded-lg text-[#9497A1] hover:text-[#F2F3F5] transition-colors cursor-pointer"
              >
                {showConfirmPassword ? (
                  <EyeOff className="h-4 w-4" strokeWidth={2} />
                ) : (
                  <Eye className="h-4 w-4" strokeWidth={2} />
                )}
              </button>
            </div>
            {confirmMismatch && (
              <p className="text-sm text-red-400">
                Las contraseñas no coinciden.
              </p>
            )}
          </div>

          <div className="pt-4 border-t border-[#31343E] flex flex-col-reverse sm:flex-row sm:justify-end gap-3">
            <button
              type="submit"
              disabled={!canSubmit}
              className="min-h-[44px] w-full sm:w-auto px-6 py-2.5 rounded-xl bg-[#258653] hover:bg-[#1E6E44] text-white text-sm font-bold uppercase tracking-wider inline-flex items-center justify-center gap-2 transition-colors cursor-pointer shadow-md disabled:opacity-50 disabled:cursor-not-allowed"
            >
              <ShieldCheck className="h-4 w-4" strokeWidth={2} />
              <span>{changePasswordMutation.isPending ? 'Actualizando...' : 'Actualizar contraseña'}</span>
            </button>
          </div>
        </form>

        {/* Panel lateral de requisitos y fortaleza */}
        <aside className="lg:col-span-5 bg-[#1E2027] border border-[#31343E] rounded-2xl p-5 sm:p-6 space-y-5">
          <div className="space-y-2.5">
            <div className="flex items-center justify-between gap-2">
              <span className="text-sm font-mono font-bold uppercase tracking-wider text-[#9497A1]">
                Fortaleza
              </span>
              <span className={cn('text-sm font-mono font-bold uppercase', strength.textClass)}>
                {strength.label}
              </span>
            </div>
            <div className="grid grid-cols-3 gap-2" aria-hidden="true">
              {[1, 2, 3].map((step) => (
                <div
                  key={step}
                  className={cn(
                    'h-2 rounded-full transition-colors',
                    strength.level >= step ? strength.barClass : 'bg-[#16181D] border border-[#31343E]'
                  )}
                />
              ))}
            </div>
          </div>

          <div className="border-t border-[#31343E] pt-4 space-y-3">
            <h5 className="text-sm font-mono font-bold uppercase tracking-wider text-[#F2F3F5]">
              Requisitos obligatorios
            </h5>
            <ul className="space-y-2.5">
              {rules.map((rule) => (
                <li
                  key={rule.id}
                  className={cn(
                    'flex items-center gap-2.5 text-sm transition-colors',
                    rule.satisfied ? 'text-emerald-400' : 'text-[#9497A1]'
                  )}
                >
                  {rule.satisfied ? (
                    <CheckCircle2 className="h-4 w-4 text-[#258653] shrink-0" strokeWidth={2} />
                  ) : (
                    <Circle className="h-4 w-4 text-[#525663] shrink-0" strokeWidth={2} />
                  )}
                  <span>{rule.label}</span>
                </li>
              ))}
            </ul>
          </div>
        </aside>
      </div>
    </div>
  )
}
