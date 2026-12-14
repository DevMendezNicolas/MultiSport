import React, { useEffect } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import {
  ArrowLeft,
  ArrowUpRight,
  Calendar,
  FileText,
  Mail,
  MapPin,
  Scale,
  ShieldCheck,
} from 'lucide-react'
import { MultiSportLogo } from '@/features/landing/components/MultiSportLogo'
import { cn } from '@/lib/utils'
import { LEGAL_DOCUMENTS, LEGAL_METADATA } from '../data/legalContent'
import type { LegalDocumentId } from '../types'

interface LegalPageProps {
  initialTab: LegalDocumentId
}

export const LegalPage: React.FC<LegalPageProps> = ({ initialTab }) => {
  const navigate = useNavigate()
  const activeDocument = LEGAL_DOCUMENTS[initialTab]

  useEffect(() => {
    window.scrollTo({ top: 0, behavior: 'smooth' })
  }, [initialTab])

  const handleTabChange = (tab: LegalDocumentId) => {
    if (tab === initialTab) return
    navigate(LEGAL_DOCUMENTS[tab].route)
  }

  return (
    <div className="min-h-screen bg-[#17181C] text-[#F2F3F5] flex flex-col font-body selection:bg-[#258653] selection:text-white">
      {/* Cabecera Superior */}
      <header className="sticky top-0 z-40 w-full bg-[#17181C]/95 backdrop-blur-xl border-b border-[#31343E]">
        <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 h-20 flex items-center justify-between gap-3">
          <Link to="/" className="flex items-center gap-2 shrink-0" aria-label="Inicio MultiSport">
            <MultiSportLogo />
          </Link>

          <div className="flex items-center gap-2 sm:gap-3">
            <Link
              to="/"
              className="min-h-[44px] px-3 sm:px-4 py-2 rounded-lg text-sm font-medium text-[#9497A1] hover:text-[#F2F3F5] hover:bg-[#22242B] border border-transparent hover:border-[#31343E] inline-flex items-center gap-2 transition-colors"
            >
              <ArrowLeft className="h-4 w-4 shrink-0" strokeWidth={1.75} />
              <span className="hidden sm:inline">Volver al inicio</span>
            </Link>

            <Link
              to="/register"
              className="min-h-[44px] px-4 py-2 rounded-lg bg-[#258653] hover:bg-[#1E6E44] text-white text-sm font-semibold inline-flex items-center gap-1.5 transition-colors shadow-sm"
            >
              <span>Registrar Complejo</span>
              <ArrowUpRight className="h-4 w-4 shrink-0" strokeWidth={2} />
            </Link>
          </div>
        </div>
      </header>

      {/* Contenido Principal */}
      <main className="flex-1 max-w-7xl w-full mx-auto px-4 sm:px-6 lg:px-8 py-8 sm:py-12 space-y-8">
        {/* Encabezado Legal y Selector de Documento */}
        <section className="bg-[#1E2027] border border-[#31343E] rounded-2xl p-6 sm:p-8 space-y-6">
          <div className="flex flex-col lg:flex-row lg:items-start lg:justify-between gap-6 pb-6 border-b border-[#31343E]">
            <div className="space-y-3 max-w-3xl">
              <div className="flex items-center gap-2.5 text-[#92D4B3]">
                {initialTab === 'terms' ? (
                  <Scale className="h-6 w-6 text-[#258653] shrink-0" strokeWidth={2} />
                ) : (
                  <ShieldCheck className="h-6 w-6 text-[#258653] shrink-0" strokeWidth={2} />
                )}
                <h1 className="text-2xl sm:text-3xl font-black tracking-tight text-[#F2F3F5] font-headline">
                  {activeDocument.title}
                </h1>
              </div>

              <p className="text-sm sm:text-base text-[#C9CCD4] leading-relaxed">
                {activeDocument.summary}
              </p>
            </div>

            <div className="bg-[#16181D] border border-[#31343E] rounded-xl p-4 space-y-2 text-sm shrink-0 lg:min-w-[290px]">
              <div className="flex items-center gap-2 text-[#C9CCD4]">
                <Calendar className="h-4 w-4 text-[#258653] shrink-0" strokeWidth={2} />
                <span>Actualización: {LEGAL_METADATA.lastUpdated}</span>
              </div>
              <div className="flex items-center gap-2 text-[#C9CCD4]">
                <FileText className="h-4 w-4 text-[#258653] shrink-0" strokeWidth={2} />
                <span className="font-mono">Versión vigente: {LEGAL_METADATA.version}</span>
              </div>
              <div className="flex items-center gap-2 text-[#C9CCD4]">
                <Mail className="h-4 w-4 text-[#258653] shrink-0" strokeWidth={2} />
                <a
                  href={`mailto:${LEGAL_METADATA.contactEmail}`}
                  className="text-[#92D4B3] hover:underline break-all"
                >
                  {LEGAL_METADATA.contactEmail}
                </a>
              </div>
            </div>
          </div>

          {/* Selector de Pestañas entre Documentos Legales */}
          <div className="flex flex-wrap items-center gap-2.5" role="tablist" aria-label="Documentos legales">
            {(['terms', 'privacy'] as const).map((docId) => {
              const doc = LEGAL_DOCUMENTS[docId]
              const isActive = initialTab === docId
              const Icon = docId === 'terms' ? Scale : ShieldCheck

              return (
                <button
                  key={docId}
                  type="button"
                  role="tab"
                  aria-selected={isActive}
                  onClick={() => handleTabChange(docId)}
                  className={cn(
                    'min-h-[44px] px-5 py-2.5 rounded-xl text-sm font-bold transition-all inline-flex items-center gap-2 cursor-pointer',
                    isActive
                      ? 'bg-[#258653] text-white shadow-md shadow-[#258653]/20'
                      : 'bg-[#16181D] text-[#9497A1] border border-[#31343E] hover:text-[#F2F3F5] hover:bg-[#262933]'
                  )}
                >
                  <Icon className="h-4 w-4 shrink-0" strokeWidth={2} />
                  <span>{doc.tabLabel}</span>
                </button>
              )
            })}
          </div>
        </section>

        {/* Índice Lateral Sticky + Cuerpo del Documento */}
        <div className="grid grid-cols-1 lg:grid-cols-12 gap-8 items-start">
          {/* Índice de Secciones */}
          <aside className="lg:col-span-4 lg:sticky lg:top-28 bg-[#1E2027] border border-[#31343E] rounded-2xl p-5 space-y-4">
            <h2 className="text-sm font-mono font-bold uppercase tracking-wider text-[#9497A1]">
              Contenido del documento
            </h2>
            <nav aria-label="Índice de secciones" className="flex flex-col gap-1">
              {activeDocument.sections.map((section) => (
                <a
                  key={section.id}
                  href={`#${section.id}`}
                  className="min-h-[44px] px-3 py-2 rounded-lg text-sm text-[#C9CCD4] hover:text-[#F2F3F5] hover:bg-[#16181D] flex items-center transition-colors"
                >
                  {section.title}
                </a>
              ))}
            </nav>

            <div className="pt-4 border-t border-[#31343E] space-y-2 text-sm text-[#9497A1]">
              <div className="flex items-start gap-2">
                <MapPin className="h-4 w-4 text-[#258653] shrink-0 mt-0.5" strokeWidth={2} />
                <span>Jurisdicción: {LEGAL_METADATA.jurisdiction}</span>
              </div>
            </div>
          </aside>

          {/* Cláusulas y Secciones */}
          <article className="lg:col-span-8 bg-[#1E2027] border border-[#31343E] rounded-2xl p-6 sm:p-8 lg:p-10 space-y-8">
            {activeDocument.sections.map((section) => (
              <section
                key={section.id}
                id={section.id}
                className="scroll-mt-28 pb-8 border-b border-[#31343E]/70 last:pb-0 last:border-b-0 space-y-3"
              >
                <h2 className="text-lg sm:text-xl font-bold text-[#F2F3F5] font-headline tracking-tight">
                  {section.title}
                </h2>

                {section.paragraphs.map((paragraph, index) => (
                  <p key={index} className="text-sm sm:text-base text-[#C9CCD4] leading-relaxed">
                    {paragraph}
                  </p>
                ))}

                {section.bullets && section.bullets.length > 0 && (
                  <ul className="space-y-2 pt-1 pl-5 list-disc marker:text-[#258653]">
                    {section.bullets.map((bullet, index) => (
                      <li key={index} className="text-sm sm:text-base text-[#C9CCD4] leading-relaxed">
                        {bullet}
                      </li>
                    ))}
                  </ul>
                )}
              </section>
            ))}

            {/* Bloque de Contacto Legal al Cierre */}
            <div className="pt-6 border-t border-[#31343E] flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
              <div className="space-y-1">
                <h3 className="text-base font-bold text-[#F2F3F5]">
                  Consultas legales y ejercicio de derechos
                </h3>
                <p className="text-sm text-[#9497A1]">
                  Para consultas sobre estos documentos o solicitudes vinculadas a datos personales, escribinos a{' '}
                  <a
                    href={`mailto:${LEGAL_METADATA.contactEmail}`}
                    className="text-[#92D4B3] font-medium hover:underline"
                  >
                    {LEGAL_METADATA.contactEmail}
                  </a>
                  .
                </p>
              </div>

              <Link
                to={initialTab === 'terms' ? '/privacidad' : '/terminos'}
                className="min-h-[44px] px-4 py-2.5 rounded-xl bg-[#16181D] hover:bg-[#262933] border border-[#31343E] text-sm font-semibold text-[#F2F3F5] inline-flex items-center justify-center gap-2 shrink-0 transition-colors"
              >
                <span>
                  {initialTab === 'terms' ? 'Ver Política de Privacidad' : 'Ver Términos y Condiciones'}
                </span>
                <ArrowUpRight className="h-4 w-4 text-[#258653]" strokeWidth={2} />
              </Link>
            </div>
          </article>
        </div>
      </main>

      {/* Pie de Página */}
      <footer className="w-full bg-[#111215] border-t border-[#31343E] py-6 px-4 text-sm text-[#9497A1]">
        <div className="max-w-7xl mx-auto flex flex-col sm:flex-row items-center justify-between gap-4">
          <div className="flex items-center gap-2 font-mono">
            <ShieldCheck className="h-4 w-4 text-[#258653] shrink-0" strokeWidth={2} />
            <span>© 2026 {LEGAL_METADATA.legalEntityName}. Todos los derechos reservados.</span>
          </div>
          <div className="flex items-center gap-4">
            <Link to="/terminos" className="min-h-[44px] inline-flex items-center hover:text-[#F2F3F5] transition-colors">
              Términos y Condiciones
            </Link>
            <Link to="/privacidad" className="min-h-[44px] inline-flex items-center hover:text-[#F2F3F5] transition-colors">
              Política de Privacidad
            </Link>
          </div>
        </div>
      </footer>
    </div>
  )
}
