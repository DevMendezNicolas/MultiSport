import React from 'react'
import { Link } from 'react-router-dom'
import { ArrowRight } from 'lucide-react'
import { CourtOperationalCards } from '@/features/courts'
import { cn } from '@/lib/utils'

import courtsTriptychImg from '@/assets/home-page/courts-triptych.jpg'
import eventsDashboardImg from '@/assets/home-page/events-dashboard.webp'
import athleteActionImg from '@/assets/home-page/athlete-action.jpg'
import courtPadelImg from '@/assets/home-page/court-padel.jpg'
import courtSoccerImg from '@/assets/home-page/court-soccer.jpg'
import sportsEquipmentImg from '@/assets/home-page/sports-equipment.jpg'

interface OperationalModule {
  to: string
  title: string
  description: string
  actionText: string
  image: string
  imageAlt: string
  isPrimary?: boolean
}

export const DashboardOverview: React.FC = () => {
  const modules: OperationalModule[] = [
    {
      to: '/admin/courts',
      title: 'Administrar Canchas',
      description:
        'Configuración de superficies deportivas, esquemas tarifarios, iluminación y bloqueos operativos.',
      actionText: 'Gestionar Canchas',
      image: courtsTriptychImg,
      imageAlt: 'Tríptico de canchas deportivas: básquet, fútbol y pádel',
      isPrimary: true,
    },
    {
      to: '/admin/events',
      title: 'Eventos',
      description:
        'Reserva de eventos privados, cumpleaños y jornadas multicancha con precio personalizado y seguimiento de pagos.',
      actionText: 'Gestionar Eventos',
      image: eventsDashboardImg,
      imageAlt: 'Encuentro deportivo privado y terraza de eventos junto a las canchas del complejo',
    },
    {
      to: '/admin/tournaments',
      title: 'Torneos',
      description:
        'Organización de competencias, generación de fixtures, zonas, tablas y llaves de eliminación directa.',
      actionText: 'Organizar Torneos',
      image: athleteActionImg,
      imageAlt: 'Acción deportiva en cancha y torneos',
    },
    {
      to: '/admin/coupons',
      title: 'Cupones de Descuento',
      description:
        'Promociones porcentuales o por monto fijo, beneficios exclusivos por cliente o deporte y seguimiento de canjes.',
      actionText: 'Gestionar Cupones',
      image: sportsEquipmentImg,
      imageAlt: 'Equipamiento deportivo para promociones y beneficios del complejo',
    },
    {
      to: '/admin/statistics',
      title: 'Estadísticas',
      description:
        'Panel financiero y operativo del complejo: ingresos reales, ocupación de canchas, rendimiento de torneos, eventos, clientes y cupones.',
      actionText: 'Ver Estadísticas',
      image: courtSoccerImg,
      imageAlt: 'Vista aérea de cancha deportiva para análisis operativo y estadístico del complejo',
    },
    {
      to: '/admin/settings',
      title: 'Configuración del Predio',
      description:
        'Horarios comerciales de apertura y cierre, identidad institucional y datos bancarios para señas.',
      actionText: 'Configurar Predio',
      image: courtPadelImg,
      imageAlt: 'Instalaciones cubiertas y parámetros del predio',
    },
  ]

  return (
    <div className="space-y-8 pb-8 bg-[#17181C] text-[#F2F3F5]">
      {/* Grilla Operativa de Canchas del Predio */}
      <section className="space-y-4">
        <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-2 border-b border-[#31343E] pb-3">
          <div>
            <h2 className="text-xl sm:text-2xl font-headline font-black uppercase tracking-tight text-[#F2F3F5]">
              Canchas del Establecimiento
            </h2>
            <p className="text-sm text-[#9497A1] mt-0.5 font-medium">
              Selecciona una cancha para abrir su planilla diaria de turnos y operar en tiempo real
            </p>
          </div>
          <span className="text-sm font-bold text-[#9497A1] bg-[#22242B] border border-[#31343E] px-3 py-1 rounded-lg self-start sm:self-auto">
            Estado en Vivo
          </span>
        </div>

        <CourtOperationalCards />
      </section>

      {/* Grilla de Módulos de Gestión */}
      <section className="space-y-4 pt-4">
        <div className="flex items-center justify-between border-b border-[#31343E] pb-3">
          <h2 className="text-xl sm:text-2xl font-headline font-black uppercase tracking-tight text-[#F2F3F5]">
            Módulos del Establecimiento
          </h2>
          <span className="text-sm font-bold text-[#9497A1] bg-[#22242B] border border-[#31343E] px-3 py-1 rounded-lg">
            {modules.length} Módulos Disponibles
          </span>
        </div>

        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-6">
          {modules.map((module) => (
            <article
              key={module.to}
              className="group relative bg-[#22242B] border border-[#31343E] hover:border-[#D46211] rounded-xl shadow-md transition-all flex flex-col overflow-hidden"
            >
              {/* Fotografía de Cabecera */}
              <div className="relative h-44 w-full overflow-hidden border-b border-[#31343E] bg-[#17181C]">
                <img
                  src={module.image}
                  alt={module.imageAlt}
                  className="w-full h-full object-cover object-center transition-transform duration-700 group-hover:scale-105"
                  loading="lazy"
                  decoding="async"
                />
              </div>

              {/* Cuerpo de la Card */}
              <div className="p-5 flex flex-col justify-between flex-1 space-y-4">
                <div className="space-y-2">
                  <h3 className="text-base font-headline font-bold text-[#F2F3F5] tracking-tight transition-colors group-hover:text-[#D46211]">
                    {module.title}
                  </h3>
                  <p className="text-sm text-[#9497A1] leading-relaxed font-medium">
                    {module.description}
                  </p>
                </div>

                <div className="pt-2">
                  <Link
                    to={module.to}
                    className={cn(
                      'min-h-[44px] px-4 py-2 rounded-xl text-sm font-bold uppercase tracking-wider inline-flex items-center justify-between w-full transition-all cursor-pointer',
                      module.isPrimary
                        ? 'bg-[#327357] text-white hover:bg-[#285E46] shadow-sm'
                        : 'bg-[#17181C] text-[#F2F3F5] hover:bg-[#292A2E] border border-[#31343E]'
                    )}
                  >
                    <span>{module.actionText}</span>
                    <ArrowRight
                      className="h-4 w-4 transition-transform group-hover:translate-x-1"
                      strokeWidth={2}
                    />
                  </Link>
                </div>
              </div>
            </article>
          ))}
        </div>
      </section>
    </div>
  )
}
