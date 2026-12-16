import { BrowserRouter, Routes, Route, Navigate } from 'react-router-dom'
import { QueryClientProvider } from '@tanstack/react-query'
import { queryClient } from '@/lib/queryClient'
import { Toaster } from 'sonner'
import { LandingPage } from '@/features/landing'
import { LegalPage } from '@/features/legal'
import { LoginPage, RegisterPage, VerifyEmailPage, OnboardingWizardPage, AuthProvider } from '@/features/auth'
import { ProtectedRoute } from '@/components/layout/ProtectedRoute'
import { AdminLayout } from '@/components/layout/AdminLayout'
import { DashboardOverview } from '@/features/admin'
import { CourtsManagementPage, EditCourtPage } from '@/features/courts'
import { SportsManagementPage } from '@/features/sports'
import { BookingsManagementPage } from '@/features/bookings'
import { ComplexSettingsPage } from '@/features/complex'
import {
  CreateTournamentPage,
  TournamentDetailPage,
  TournamentsListPage,
} from '@/features/tournaments'
import { CustomerDetailPage, CustomersListPage } from '@/features/customers'
import { CouponsManagementPage } from '@/features/coupons'
import { StatisticsPage } from '@/features/statistics'
import {
  CreateEventPage,
  EditEventPage,
  EventDetailPage,
  EventsListPage,
} from '@/features/events'

function App() {
  return (
    <QueryClientProvider client={queryClient}>
      <AuthProvider>
        <BrowserRouter>
          <Routes>
            {/* Rutas Públicas */}
            <Route path="/" element={<LandingPage />} />
            <Route path="/login" element={<LoginPage />} />
            <Route path="/register" element={<RegisterPage />} />
            <Route path="/verify-email" element={<VerifyEmailPage />} />
            <Route path="/terminos" element={<LegalPage initialTab="terms" />} />
            <Route path="/privacidad" element={<LegalPage initialTab="privacy" />} />
            <Route path="/legal" element={<Navigate to="/terminos" replace />} />

            {/* Rutas Protegidas del Panel de Administración */}
            <Route element={<ProtectedRoute />}>
              <Route path="/admin/onboarding" element={<OnboardingWizardPage />} />
              <Route path="/admin" element={<AdminLayout />}>
                <Route index element={<DashboardOverview />} />
                <Route path="bookings" element={<BookingsManagementPage />} />
                <Route path="courts" element={<CourtsManagementPage />} />
                <Route path="courts/:id/edit" element={<EditCourtPage />} />
                <Route path="sports" element={<SportsManagementPage />} />
                <Route path="tournaments" element={<TournamentsListPage />} />
                <Route path="tournaments/new" element={<CreateTournamentPage />} />
                <Route path="tournaments/:id" element={<TournamentDetailPage />} />
                <Route path="customers" element={<CustomersListPage />} />
                <Route path="customers/:id" element={<CustomerDetailPage />} />
                <Route path="coupons" element={<CouponsManagementPage />} />
                <Route path="events" element={<EventsListPage />} />
                <Route path="events/new" element={<CreateEventPage />} />
                <Route path="events/:id" element={<EventDetailPage />} />
                <Route path="events/:id/edit" element={<EditEventPage />} />
                <Route path="statistics" element={<StatisticsPage />} />
                <Route path="finances" element={<Navigate to="/admin/statistics" replace />} />
                <Route path="settings" element={<ComplexSettingsPage />} />
              </Route>
            </Route>

            {/* Fallback */}
            <Route path="*" element={<Navigate to="/" replace />} />
          </Routes>
        </BrowserRouter>
        <Toaster position="top-right" theme="dark" richColors />
      </AuthProvider>
    </QueryClientProvider>
  )
}

export default App
