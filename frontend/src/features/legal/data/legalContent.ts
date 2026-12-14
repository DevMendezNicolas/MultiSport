import type { LegalDocument, LegalDocumentId, LegalMetadata } from '../types'

/**
 * Datos centrales del titular y versión vigente.
 * Modificar únicamente este bloque para actualizar contacto, razón social o versión en todo el módulo legal.
 */
export const LEGAL_METADATA: LegalMetadata = {
  brandName: 'MultiSport',
  legalEntityName: 'MultiSport Pro Club OS',
  contactEmail: 'legales@multisport.com',
  jurisdiction: 'Ciudad Autónoma de Buenos Aires, República Argentina',
  version: '2026.12',
  lastUpdated: '14 de diciembre de 2026',
  aaipAuthorityName: 'Agencia de Acceso a la Información Pública (AAIP)',
}

export const LEGAL_DOCUMENTS: Record<LegalDocumentId, LegalDocument> = {
  terms: {
    id: 'terms',
    route: '/terminos',
    tabLabel: 'Términos y Condiciones',
    title: 'Términos y Condiciones de Uso',
    summary:
      'Condiciones que regulan el acceso y uso de la plataforma SaaS MultiSport por parte de complejos deportivos, administradores y personal autorizado.',
    sections: [
      {
        id: 'objeto-aceptacion',
        title: '1. Objeto y aceptación del servicio',
        paragraphs: [
          `Los presentes Términos y Condiciones regulan el acceso, registro y utilización de la plataforma de software como servicio (SaaS) ${LEGAL_METADATA.brandName}, orientada a la gestión operativa de complejos deportivos, agendas de canchas, turnos fijos, eventos, clientes, cupones y torneos.`,
          `Al crear una cuenta de complejo deportivo y marcar la casilla de aceptación, el titular o representante autorizado declara contar con capacidad legal suficiente para obligar al establecimiento y acepta quedar sujeto a la versión vigente (${LEGAL_METADATA.version}) de estos Términos y Condiciones y de la Política de Privacidad.`,
        ],
      },
      {
        id: 'registro-seguridad-cuenta',
        title: '2. Registro de complejos y seguridad de credenciales',
        paragraphs: [
          'Para operar el sistema, el administrador debe registrar un nombre de complejo, un correo electrónico válido y una contraseña que cumpla los requisitos mínimos de seguridad, además de completar la verificación por correo electrónico.',
          'El complejo es responsable de la veracidad, actualización y exactitud de los datos institucionales, fiscales y bancarios (CUIT, alias/CBU, dirección, teléfono y horarios) cargados en su panel de configuración.',
        ],
        bullets: [
          'Las credenciales de acceso son personales e intransferibles; el administrador es responsable por toda operación realizada desde su cuenta.',
          'Ante cualquier sospecha de acceso no autorizado, el usuario debe cambiar su contraseña de inmediato desde Configuración > Seguridad, lo que revocará todas las sesiones activas en otros dispositivos.',
          'MultiSport podrá suspender preventivamente cuentas frente a indicios razonables de uso fraudulento, suplantación de identidad o compromiso de seguridad.',
        ],
      },
      {
        id: 'rol-plataforma-deslinde',
        title: '3. Rol de MultiSport y responsabilidad del complejo deportivo',
        paragraphs: [
          `${LEGAL_METADATA.brandName} provee exclusivamente infraestructura tecnológica y herramientas de gestión interna. MultiSport no administra ni explota instalaciones deportivas, no organiza los torneos ni actúa como entidad financiera o procesador de pagos.`,
          'Toda relación comercial, deportiva, civil o fiscal entre el complejo deportivo y sus jugadores, clientes o participantes de torneos existe exclusivamente entre dichas partes.',
        ],
        bullets: [
          'Políticas de cobro, señas, CBU/Alias, reembolsos, reprogramaciones y cancelaciones: son definidas, comunicadas y ejecutadas únicamente por cada complejo deportivo.',
          'Facturación e impuestos: cada complejo es el único responsable de emitir comprobantes fiscales y cumplir sus obligaciones ante ARCA / AFIP y organismos locales.',
          'Seguridad física e instalaciones: el estado de las canchas, seguros, aptos médicos de jugadores, reglamentos de torneos y admisión en el predio recaen exclusivamente sobre el complejo.',
        ],
      },
      {
        id: 'uso-modulos-operativos',
        title: '4. Gestión de agenda, turnos, eventos, cupones y torneos',
        paragraphs: [
          'La plataforma provee mecanismos técnicos para prevenir solapamientos horarios por cancha, calcular tarifas según disciplina y franja horaria, gestionar cupones de descuento y registrar inscripciones, fixtures, resultados y movimientos de caja internos.',
          'El complejo es responsable de verificar la configuración correcta de sus deportes, precios base, franjas especiales, vigencias de cupones y reglas de torneos antes de operar con clientes.',
        ],
      },
      {
        id: 'uso-aceptable',
        title: '5. Uso aceptable y conductas prohibidas',
        paragraphs: [
          'El usuario se compromete a utilizar la plataforma de buena fe, conforme a la normativa vigente y sin afectar la estabilidad del servicio ni los datos de otros complejos.',
        ],
        bullets: [
          'Intentar eludir controles de autenticación, límites de peticiones (rate limiting), aislamiento multi-tenant o medidas de seguridad de la API.',
          'Realizar ingeniería inversa, scraping automatizado no autorizado, pruebas de intrusión sin permiso escrito o cargas maliciosas.',
          'Utilizar la plataforma para actividades ilícitas, envío de spam o almacenamiento de datos personales sin base legal suficiente.',
        ],
      },
      {
        id: 'propiedad-intelectual',
        title: '6. Propiedad intelectual y titularidad de los datos',
        paragraphs: [
          `El código fuente, diseño de interfaz, marca, logotipos, arquitectura, documentación y demás activos de ${LEGAL_METADATA.brandName} son propiedad exclusiva de sus titulares y se encuentran protegidos por la legislación de propiedad intelectual aplicable.`,
          'El complejo deportivo conserva la plena titularidad sobre los datos operativos, listados de clientes, reservas, configuraciones de canchas y torneos que cargue en la plataforma, otorgando a MultiSport únicamente una licencia limitada y necesaria para alojar, procesar y respaldar dicha información con el fin de prestar el servicio.',
        ],
      },
      {
        id: 'disponibilidad-mantenimiento',
        title: '7. Disponibilidad, mantenimiento y respaldos',
        paragraphs: [
          'MultiSport aplica buenas prácticas de infraestructura, monitoreo y copias de seguridad periódicas para mantener una operación continua y estable.',
          'No obstante, podrán producirse interrupciones temporales por tareas de mantenimiento programado, actualizaciones de seguridad o fallas de terceros proveedores de nube o conectividad. MultiSport procurará realizar mantenimientos en horarios de baja demanda.',
        ],
      },
      {
        id: 'limitacion-responsabilidad',
        title: '8. Limitación de responsabilidad',
        paragraphs: [
          'En la máxima medida permitida por la legislación argentina vigente, MultiSport no será responsable por lucro cesante, pérdida de oportunidades comerciales, disputas por señas o cobros entre el complejo y sus clientes, ni por daños derivados de cortes de internet del establecimiento, configuraciones erróneas cargadas por el operador o uso indebido de credenciales.',
        ],
      },
      {
        id: 'suspension-baja-registros',
        title: '9. Baja de cuenta y trazabilidad de registros',
        paragraphs: [
          'El administrador puede solicitar la baja de su complejo en cualquier momento escribiendo al correo de contacto legal. Por integridad contable y auditoría interna, los registros financieros asentados en la plataforma se manejan mediante ajustes y devoluciones documentadas, evitando borrados destructivos que alteren la trazabilidad.',
        ],
      },
      {
        id: 'modificaciones-jurisdiccion',
        title: '10. Modificaciones, vigencia y jurisdicción aplicable',
        paragraphs: [
          'MultiSport podrá actualizar estos Términos y Condiciones para reflejar nuevas funcionalidades, mejoras de seguridad o exigencias normativas, indicando siempre la nueva fecha de actualización y versión.',
          `Estos Términos se rigen por las leyes de la República Argentina. Ante cualquier controversia derivada de su interpretación o ejecución, las partes se someten a la jurisdicción de los tribunales ordinarios competentes de ${LEGAL_METADATA.jurisdiction}, salvo norma imperativa de orden público en contrario.`,
        ],
      },
    ],
  },
  privacy: {
    id: 'privacy',
    route: '/privacidad',
    tabLabel: 'Política de Privacidad',
    title: 'Política de Privacidad y Cookies',
    summary:
      'Detalle sobre cómo recopilamos, protegemos y tratamos los datos personales y las cookies técnicas conforme a la Ley N.º 25.326 de Protección de Datos Personales.',
    sections: [
      {
        id: 'marco-normativo',
        title: '1. Marco normativo y compromiso de privacidad',
        paragraphs: [
          `En ${LEGAL_METADATA.brandName} tratamos los datos personales con estricta confidencialidad y en cumplimiento de la Ley N.º 25.326 de Protección de Datos Personales de la República Argentina, su Decreto Reglamentario N.º 1558/2001 y las disposiciones de la ${LEGAL_METADATA.aaipAuthorityName}.`,
          'Esta Política explica qué información recopilamos de los administradores de complejos deportivos, cómo resguardamos los datos operativos que cada complejo carga en su cuenta y qué mecanismos existen para ejercer los derechos de los titulares.',
        ],
      },
      {
        id: 'datos-recopilados-complejo',
        title: '2. Datos recopilados del complejo y sus administradores',
        paragraphs: [
          'Al registrar y configurar un establecimiento en la plataforma, recopilamos únicamente los datos necesarios para autenticar la cuenta, prestar el servicio y mantener trazabilidad legal:',
        ],
        bullets: [
          'Datos de acceso y verificación: correo electrónico, contraseña almacenada exclusivamente como hash criptográfico, rol y estado de verificación.',
          'Datos institucionales y comerciales opcionales: nombre del complejo, CUIT, alias o CBU para señas, dirección física, ciudad, teléfono de contacto y horarios de atención.',
          'Registro de consentimiento y auditoría: fecha y hora UTC de aceptación de Términos y Política de Privacidad, versión aceptada y marcas de auditoría operativa.',
          'Datos técnicos de seguridad: registros de inicio de sesión, intentos fallidos para prevención de fuerza bruta, dirección IP en límites de tasa (rate limiting) e identificadores de correlación.',
        ],
      },
      {
        id: 'datos-terceros-encargado',
        title: '3. Datos de clientes, jugadores y equipos cargados por el complejo',
        paragraphs: [
          'En el uso diario de MultiSport, cada complejo puede cargar datos de sus propios clientes, delegados o jugadores (nombre, apellido, teléfono, correo electrónico, documento opcional, historial de turnos, pagos o participación en torneos).',
          'Respecto de esa información, el Complejo Deportivo actúa como Responsable del Tratamiento y garantiza contar con base legal o consentimiento válido de sus clientes. MultiSport actúa exclusivamente como Encargado de Tratamiento tecnológico, manteniendo los datos estrictamente aislados por complejo (complex_id) y sin utilizarlos para fines comerciales propios ni compartirlos con terceros.',
        ],
      },
      {
        id: 'finalidad-tratamiento',
        title: '4. Finalidad del tratamiento',
        paragraphs: [
          'Utilizamos la información recopilada exclusivamente para:',
        ],
        bullets: [
          'Crear, verificar y administrar la cuenta del complejo deportivo y sus módulos operativos.',
          'Enviar correos estrictamente transaccionales (verificación de cuenta, recuperación de contraseña o alertas críticas de seguridad).',
          'Prevenir accesos no autorizados, fraudes, abuso de endpoints y solapamientos operativos.',
          'Brindar soporte técnico solicitado por el administrador y cumplir requerimientos legales válidos.',
        ],
      },
      {
        id: 'seguridad-criptografia',
        title: '5. Medidas de seguridad técnica y criptográfica',
        paragraphs: [
          'MultiSport implementa controles de seguridad alineados con buenas prácticas de la industria para proteger la confidencialidad, integridad y disponibilidad de los datos:',
        ],
        bullets: [
          'Contraseñas protegidas mediante hashing irreversible con BCrypt (factor de costo >= 12); nunca se almacenan ni registran en texto plano.',
          'Comunicaciones cifradas en tránsito mediante TLS/HTTPS y consultas parametrizadas contra base de datos PostgreSQL.',
          'Tokens de acceso JWT de vida corta y rotación de refresh tokens con detección de reuso y revocación inmediata de todas las sesiones ante cambio o restablecimiento de contraseña.',
          'Encabezados HTTP defensivos (X-Content-Type-Options, X-Frame-Options, Referrer-Policy, CSP) y rate limiting sobre endpoints sensibles de autenticación.',
        ],
      },
      {
        id: 'cookies-almacenamiento-local',
        title: '6. Política de cookies y almacenamiento técnico',
        paragraphs: [
          'MultiSport utiliza únicamente cookies y mecanismos de almacenamiento del navegador estrictamente necesarios para el funcionamiento seguro de la sesión. No utilizamos cookies publicitarias ni rastreadores de marketing de terceros.',
        ],
        bullets: [
          'Cookie de sesión refreshToken: configurada con atributos HttpOnly, Secure y SameSite=Strict para renovar la sesión de forma segura sin exponer credenciales a scripts del navegador.',
          'Almacenamiento local técnico (localStorage / BroadcastChannel): utilizado únicamente para sincronizar el cierre de sesión y el control de inactividad entre múltiples pestañas abiertas del mismo navegador.',
        ],
      },
      {
        id: 'conservacion-datos',
        title: '7. Plazos de conservación de la información',
        paragraphs: [
          'Los datos se conservan mientras la cuenta del complejo permanezca activa o mientras resulten necesarios para cumplir con el servicio contratado y las obligaciones legales o de auditoría aplicables.',
          'Una vez solicitada la baja definitiva, los datos personales serán suprimidos o anonimizados de manera segura dentro de los plazos legales, resguardando únicamente la información que deba conservarse por mandato legal o defensa ante reclamos.',
        ],
      },
      {
        id: 'cesion-proveedores',
        title: '8. Proveedores tecnológicos y cesión a terceros',
        paragraphs: [
          'MultiSport no vende, alquila ni comercializa datos personales. Solo podrán acceder a datos estrictamente necesarios proveedores de infraestructura en la nube, base de datos o envío de correo transaccional sujetos a deberes de confidencialidad y seguridad equivalentes, o autoridades judiciales/administrativas mediando orden competente.',
        ],
      },
      {
        id: 'derechos-arco-aaip',
        title: '9. Derechos ARCO y contacto del titular de los datos',
        paragraphs: [
          `El titular de los datos personales tiene la facultad de ejercer los derechos de Acceso, Rectificación, Actualización y Supresión en forma gratuita (a intervalos no inferiores a seis meses, salvo que se acredite un interés legítimo conforme al artículo 14, inciso 3 de la Ley N.º 25.326) enviando una solicitud a ${LEGAL_METADATA.contactEmail}.`,
          `Asimismo, se informa que la ${LEGAL_METADATA.aaipAuthorityName}, en su carácter de Órgano de Control de la Ley N.º 25.326, tiene la atribución de atender las denuncias y reclamos que interpongan quienes resulten afectados en sus derechos por incumplimiento de las normas vigentes en materia de protección de datos personales.`,
        ],
      },
    ],
  },
}
