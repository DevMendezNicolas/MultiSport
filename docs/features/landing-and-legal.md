# Landing Pública, Sistema y Módulo Legal (`Landing`, `System` y `Legal`)

## 1. Propósito, Actores y Alcance

- **Objetivo funcional:** Proveer la presencia comercial pública de MultiSport (demostración interactiva de agenda y captura embebida de leads), el endpoint operativo de sistema (`/api/v1/system/info`) y las páginas legales públicas bajo normativa argentina (`/terminos` y `/privacidad`) integradas con el flujo de registro y pies de página.
- **Actores:** Visitante público, administrador interesado en solicitar demo o registrar su complejo.
- **Aislamiento multi-tenant:** Las vistas públicas no exponen datos reales de ningún complejo; la agenda interactiva de la landing opera con datos ficticios encapsulados (`demoAgendaData.ts`).

---

## 2. Diagrama de Flujo y Actividad

```mermaid
flowchart LR
    LP["LandingPage (/)"] -->|"Agenda Demo"| DEMO["HeroInteractiveAgenda -> DemoBookingPreviewSheet"]
    LP -->|"Solicitud Demo embebida"| LEAD["DemoContactSection"]
    LP -->|"CTA Registrar / Login"| AUTH["/register o /login"]
    LP & AUTH -->|"Links Footer / Checkbox target='_blank'"| LEG["LegalPage (/terminos | /privacidad)"]
    LEG -->|"Metadatos centralizados"| DATA["legalContent.ts (Ley 25.326 / Versión 2026.12)"]
    SYS["Monitoreo externo"] -->|"GET /health | GET /api/v1/system/info"| API["SystemEndpoints"]
```

---

## 3. Flujo Frontend ↔ Backend

### Frontend (`frontend/src/features/landing/` y `frontend/src/features/legal/`)
- **Rutas públicas en `App.tsx`:**
  - `/` → `LandingPage.tsx` (`LandingNavbar`, `HeroSection`, `SportsTicker`, `OperationsSection`, `SimpleWorkflowSection`, `TeamBannerSection`, `FaqSection`, `FinalCtaSection`, `DemoContactSection`, `LandingFooter`).
  - `/terminos` → `LegalPage` (`initialTab="terms"`).
  - `/privacidad` → `LegalPage` (`initialTab="privacy"`).
  - `/legal` → redirección automática a `/terminos`.
- **Componentes clave:**
  - `DemoBookingPreviewSheet.tsx`: `Sheet` lateral interactivo de ejemplo de turno (sin hooks condicionales).
  - `MultiSportLogo.tsx`: identidad visual transparente de MultiSport.
  - `LegalPage.tsx` + `legalContent.ts`: visor de **Términos y Condiciones de Uso** y **Política de Privacidad y Cookies** con selector por pestañas, índice lateral sticky y metadatos centralizados (`LEGAL_METADATA`).

### Endpoints API de Sistema (`backend/MultiSport.Api/Features/System/`)

| Método | Ruta | Auth | Propósito |
| :--- | :--- | :--- | :--- |
| `GET` | `/health` | Público | Health check operativo de ASP.NET Core |
| `GET` | `/api/v1/system/info` | Público | Retorna `SystemInfoResponse` (`Application`, `Version`, `Environment`, `TimestampUtc`) |

---

## 4. Persistencia y Relación con Otros Módulos

- La landing pública y las páginas legales no requieren persistencia propia en PostgreSQL.
- La aceptación de los documentos publicados en `legalContent.ts` (`version: '2026.12'`) queda auditada en `users` (`terms_accepted_at_utc`, `privacy_accepted_at_utc`, `terms_version`) a través del módulo [Auth](auth.md).

---

## 5. Reglas de Negocio e Invariantes Críticos

- **Zero-Popup en Landing y Auth:** La solicitud de demo (`DemoContactSection`) está embebida en página; la vista previa de turno demo usa `DemoBookingPreviewSheet` (`Sheet`).
- **Preservación de formulario en `/register`:** Los enlaces a `/terminos` y `/privacidad` dentro del checkbox de registro abren en pestaña nueva (`target="_blank" rel="noopener noreferrer"`) para evitar perder el formulario parcialmente completado.
- **Marco legal argentino (Ley N.º 25.326):** Diferencia el rol SaaS de MultiSport frente a la responsabilidad comercial/fiscal de cada complejo, documenta cookies técnicas (`refreshToken` HttpOnly) y expone derechos ARCO / AAIP.

---

## 6. Manejo de Errores y Cobertura de Pruebas

- La validación de aceptación legal al registrarse está cubierta por [RegisterLegalAcceptanceTests.cs](../../backend/MultiSport.Tests/Auth/RegisterLegalAcceptanceTests.cs).
- Verificación estática de frontend (`oxlint` + `tsc -b && vite build`) sobre `LandingPage`, `DemoBookingPreviewSheet` y `LegalPage`.
