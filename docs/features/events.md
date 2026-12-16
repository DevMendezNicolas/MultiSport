# Eventos Sociales y Corporativos Multi-Cancha (`Events`)

## 1. Propósito, Actores y Alcance

- **Objetivo funcional:** Gestionar reservas grupales (cumpleaños, torneos relámpago privados, eventos corporativos) que bloquean una o varias canchas en simultáneo con cotización fija o por hora, seguimiento de cobros/señas en caja propia, edición y autocompletado automático al finalizar.
- **Actores:** Administrador u operador (`complex_admin`), más el proceso automático `EventCompletionBackgroundService`.
- **Aislamiento multi-tenant:** Eventos, canchas asociadas y pagos pertenecen estrictamente al `complex_id` del complejo.

---

## 2. Diagrama de Flujo y Actividad

```mermaid
flowchart TD
    FORM["EventFormPage (/admin/events/new | :id/edit)"] -->|"POST /api/v1/events/availability"| AV["Verifica disponibilidad multi-cancha"]
    FORM -->|"POST /api/v1/events/reference-price y /quote"| PR["Calcula tarifa de referencia y cotización"]
    FORM -->|"POST /api/v1/events"| TRX["Transacción EventRepository:\n1. INSERT events\n2. INSERT event_courts\n3. INSERT bookings (event_id != NULL) por cada cancha\n4. INSERT event_payments si hay seña"]
    TRX -->|"Solapamiento GiST (23P01)"| ERR409["409 Conflict"]
    TRX -->|"OK"| DET["EventDetailPage (/admin/events/:id)\nCobros, edición o cancelación"]
    BG["EventCompletionBackgroundService\n(Cada 60s)"] -->|"end_time_utc <= UTC now"| COMP["Transiciona confirmed -> completed"]
```

---

## 3. Flujo Frontend ↔ Backend

### Frontend (`frontend/src/features/events/`)
- **Rutas dedicadas (Zero-Popup):**
  - `/admin/events` → `EventsListPage.tsx`
  - `/admin/events/new` → `EventFormPage.tsx` (`CreateEventPage`)
  - `/admin/events/:id` → `EventDetailPage.tsx`
  - `/admin/events/:id/edit` → `EventFormPage.tsx` (`EditEventPage`)
- **Componentes clave:** `EventPricingSummaryCard.tsx`, `InlineCustomerSelector.tsx` (selección o alta en línea del cliente organizador).
- **Hooks y API:** `eventsApi.ts`, `useEvents.ts`.

### Endpoints API (`/api/v1/events`)

| Método | Ruta | Auth | Propósito |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/v1/events` | JWT | Lista eventos del complejo con filtros por estado/fechas |
| `GET` | `/api/v1/events/{id:guid}` | JWT | Detalle de evento, canchas reservadas e historial de `event_payments` |
| `POST` | `/api/v1/events/availability` | JWT | Chequea disponibilidad simultánea de un conjunto de canchas en el rango horario |
| `POST` | `/api/v1/events/reference-price` | JWT | Estima costo de referencia sumando las tarifas regulares de las canchas elegidas |
| `POST` | `/api/v1/events/quote` | JWT | Calcula cotización según modo de precio (`fixed` o `hourly`) |
| `POST` | `/api/v1/events` | JWT | Crea evento, bloquea todas las canchas en `bookings` y registra seña inicial opcional |
| `PUT` | `/api/v1/events/{id:guid}` | JWT | Actualiza horario, canchas, descripción o precio manteniendo coherencia en `bookings` |
| `POST` | `/api/v1/events/{id:guid}/payments` | JWT | Registra cobros parciales o cancelación de saldo en `event_payments` |
| `POST` | `/api/v1/events/{id:guid}/cancel` | JWT | Cancela evento, libera canchas en `bookings` y registra `refund` si corresponde |

---

## 4. Persistencia, Tablas y Restricciones (PostgreSQL)

- **Tablas principales:** `events`, `event_courts`, `event_payments`, más filas espejo en `bookings` (`event_id`) que participan en `exc_bookings_no_overlap`.
- **Migraciones (`MultiSport.Database.Migrations/Features/Events/`):**
  - `202612121002_CreateEventsTable.cs`
  - `202612121003_CreateEventCourtsTable.cs`
  - `202612121004_CreateEventPaymentsTable.cs`
  - `202612121005_AlterBookingsTableAddEventColumn.cs`
  - `202612122001_AlterEventsTableAddPricingModeAndReferenceCost.cs`
  - `202612142102_AddCreatedAtIndexOnEventPayments.cs`

---

## 5. Reglas de Negocio e Invariantes Críticos

- **Bloqueo atómico multi-cancha:** Cada cancha seleccionada genera su reserva vinculada (`bookings.event_id`) dentro de la misma transacción; si una sola cancha choca con un turno o partido, falla toda la operación (`409 Conflict`).
- **Precios flexibles con referencia:** Admite precio personalizado fijo o por hora comparando contra el costo de referencia de la grilla (`reference_cost`).
- **Autocompletado periódico (`EventCompletionBackgroundService`):** Cada 60 segundos marca como `completed` eventos `confirmed` cuyo `end_time_utc` ya venció, omitiendo los cancelados.

---

## 6. Manejo de Errores y Cobertura de Pruebas

- `400 Bad Request`: rango inválido, canchas vacías o monto de pago/devolución inválido.
- `404 Not Found`: evento inexistente en el complejo.
- `409 Conflict`: colisión horaria en alguna de las canchas (`23P01`).
- **Pruebas:** [EventPricingEngineAndValidationTests.cs](../../backend/MultiSport.Tests/Events/EventPricingEngineAndValidationTests.cs), [EventIntegrationTests.cs](../../backend/MultiSport.Tests/Events/EventIntegrationTests.cs), [EventAutoCompletionIntegrationTests.cs](../../backend/MultiSport.Tests/Events/EventAutoCompletionIntegrationTests.cs).
