import React from 'react'
import { Link } from 'react-router-dom'
import { MultiSportLogo } from './MultiSportLogo'

export const LandingFooter: React.FC = () => {
  return (
    <footer className="w-full bg-[#111215] border-t border-[#31343E] py-12 text-[#9497A1] text-sm font-body">
      <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 space-y-8">
        {/* Fila superior: Marca y navegación interna */}
        <div className="flex flex-col md:flex-row items-center justify-between gap-6">
          <div className="flex flex-col items-center md:items-start gap-2 text-center md:text-left">
            <MultiSportLogo />
            <p className="text-sm text-[#9497A1] font-mono mt-1">
              Gestión de turnos y torneos para complejos deportivos de alta rotación.
            </p>
          </div>

          <nav
            aria-label="Navegación del pie de página"
            className="flex flex-wrap items-center justify-center gap-x-6 gap-y-2 text-sm font-mono uppercase tracking-wider text-[#9497A1]"
          >
            <a href="#agenda-preview" className="min-h-[44px] inline-flex items-center hover:text-[#F2F3F5] transition-colors">
              Agenda en Vivo
            </a>
            <a href="#funciones" className="min-h-[44px] inline-flex items-center hover:text-[#F2F3F5] transition-colors">
              Módulos
            </a>
            <a href="#como-funciona" className="min-h-[44px] inline-flex items-center hover:text-[#F2F3F5] transition-colors">
              Cómo funciona
            </a>
            <a href="#preguntas-frecuentes" className="min-h-[44px] inline-flex items-center hover:text-[#F2F3F5] transition-colors">
              Preguntas frecuentes
            </a>
          </nav>
        </div>

        {/* Fila inferior: Legales y Copyright */}
        <div className="pt-6 border-t border-[#31343E]/80 flex flex-col sm:flex-row items-center justify-between gap-4">
          <div className="text-sm text-[#9497A1] font-mono text-center sm:text-left">
            © 2026 MultiSport Pro Club OS. Todos los derechos reservados.
          </div>

          <div className="flex flex-wrap items-center justify-center gap-x-6 gap-y-1 text-sm">
            <Link
              to="/terminos"
              className="min-h-[44px] inline-flex items-center text-[#9497A1] hover:text-[#92D4B3] transition-colors"
            >
              Términos y Condiciones
            </Link>
            <Link
              to="/privacidad"
              className="min-h-[44px] inline-flex items-center text-[#9497A1] hover:text-[#92D4B3] transition-colors"
            >
              Políticas de Privacidad
            </Link>
          </div>
        </div>
      </div>
    </footer>
  )
}
