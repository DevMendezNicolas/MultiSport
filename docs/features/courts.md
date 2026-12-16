# Canchas, Tarifas, Imágenes y Conflictos de Edición (`Courts`)

## 1. Propósito, Actores y Alcance

- **Objetivo funcional:** Administrar la infraestructura física del complejo: alta, edición flexible y baja lógica de canchas, configuración multidisciplina (`courts_sports`), reglas tarifarias por día/franja horaria (`court_pricing_rules`), selector explícito de imagen (`image_key`), bloqueos operativos (`court_blocks`) y protección frente a reservas o partidos futuros.
- **Actores:** Administrador del complejo (`complex_admin`).
- **Aislamiento multi-tenant:** Unicidad de nombre por complejo y aislamiento de recursos por `complex_id`.

---

## 2. Diagrama de Flujo y Actividad

```mermaid
flowchart TD
    UI["CourtsManagementPage / EditCourtPage (/admin/courts, /admin/courts/:id/edit)"] -->|"GET /api/v1/courts/sports"| SP["Deportes habilitados del complejo"]
    UI -->|"Selecciona deportes + tarifas + CourtImagePicker"| REQ["POST / PUT /api/v1/courts"]
    REQ --> SVC["CourtService:\n1. Valida nombre único y deportes activos\n2. Normaliza image_key (CourtImageCatalog)\n3. Divide franjas si cruzan medianoche\n4. En edición: analiza reservas/partidos futuros"]
    SVC -->|"Conflicto con reservas/partidos futuros"| C409["409 Conflict + detalle estructurado\nCourtUpdateConflictItem[]"]
    SVC -->|"Sin conflictos"| DB[("PostgreSQL\ncourts + courts_sports + court_pricing_rules")]
```

---

## 3. Flujo Frontend ↔ Backend

### Frontend (`frontend/src/features/courts/`)
- **Rutas y navegación:**
  - `/admin/courts` → `CourtsManagementPage.tsx`: consulta con tarjetas visuales (`CourtVisualSystem`, `CourtImageFrame`), botón a agenda diaria y creación en pestaña o formulario dedicado.
  - `/admin/courts/:id/edit` → `EditCourtPage.tsx`: edición completa a pantalla dedicada con `PricingTiersEditor`, `CourtImagePicker` y resumen detallado si el backend informa conflictos futuros (`409`).
  - `DeleteCourtSheet.tsx`: confirmación en `Sheet` lateral (cumpliendo Zero-Popup Policy).
  - `CourtOperationalCards.tsx`: reutilizado en `DashboardOverview` para vista operativa en tiempo real.
- **Hooks y API:** `courtsApi.ts` y `useCourts.ts`.

### Endpoints API (`/api/v1/courts`)

| Método | Ruta | Auth | Propósito |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/v1/courts` | JWT | Lista canchas activas con deportes, tarifas base, reglas horarias e `imageKey` |
| `GET` | `/api/v1/courts/{id:guid}` | JWT | Obtiene detalle completo de una cancha del complejo |
| `POST` | `/api/v1/courts` | JWT | Crea cancha, deportes habilitados y reglas tarifarias en transacción |
| `PUT` | `/api/v1/courts/{id:guid}` | JWT | Modifica cancha con validación granular de impacto sobre compromisos futuros |
| `DELETE` | `/api/v1/courts/{id:guid}` | JWT | Baja lógica (`deleted_at`) si no compromete compromisos futuros |
| `GET` | `/api/v1/courts/sports` | JWT | Devuelve deportes habilitados del complejo para formularios de canchas y torneos |

---

## 4. Persistencia, Tablas y Restricciones (PostgreSQL)

- **Tablas principales:** `courts`, `courts_sports`, `court_pricing_rules`, `court_blocks`.
- **Catálogo de imágenes (`CourtImageCatalog.cs`):** 17 claves válidas (`8` stickers transparentes con `sticker-multidisciplina` por defecto + `9` fotografías de superficie/deporte), persistidas en `courts.image_key` sin pisar la superficie declarada (`surface_type`).
- **Migraciones (`MultiSport.Database.Migrations/Features/Courts/`):**
  - `202610011608_CreateCourtsTable.cs`
  - `202610011609_CreateCourtsSportsTable.cs`
  - `202610011610_CreateCourtPricingRulesTable.cs`
  - `202610011611_CreateCourtBlocksTable.cs`
  - `202610081000_AlterCourtPricingRulesAddCourtSportAndDuration.cs`
  - `202610091000_RemoveBufferMinutesFromCourtsTable.cs`
  - `202612141201_AlterCourtsTableAddImageKey.cs`

---

## 5. Reglas de Negocio e Invariantes Críticos

- **Edición flexible preservando compromisos vigentes (`CourtUpdateConflictCodes`):**
  - Permite agregar deportes, editar precios/duraciones futuras o modificar horarios donde no existan reservas/turnos fijos/partidos de torneo comprometidos.
  - Si se intenta **quitar un deporte con compromisos futuros** (`removed_sport_has_commitments`) o **recortar días/horarios dejando turnos o partidos fuera** (`schedule_reduction_conflicts`), devuelve `409 Conflict` con la lista exacta (`CourtUpdateConflictItem`: origen, deporte, fecha/día, rango horario y torneo si corresponde).
- **Franjas nocturnas:** Las reglas tarifarias que cruzan medianoche se particionan automáticamente por día sin permitir solapamientos en la misma dupla `(court_sport_id, day_of_week)`.

---

## 6. Manejo de Errores y Cobertura de Pruebas

- `400 Bad Request`: deportes inválidos/inactivos, precios o duraciones inválidas, `imageKey` fuera de catálogo.
- `404 Not Found`: cancha inexistente o perteneciente a otro complejo.
- `409 Conflict`: nombre de cancha duplicado, solapamiento de franjas tarifarias o conflicto con turnos/partidos futuros.
- **Pruebas:** [CourtImageIntegrationTests.cs](../../backend/MultiSport.Tests/Courts/CourtImageIntegrationTests.cs), [CourtUpdateConflictIntegrationTests.cs](../../backend/MultiSport.Tests/Courts/CourtUpdateConflictIntegrationTests.cs).
