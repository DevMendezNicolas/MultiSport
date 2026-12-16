# Directorio de Clientes y Métricas Operativas (`Customers`)

## 1. Propósito, Actores y Alcance

- **Objetivo funcional:** Centralizar el padrón de clientes del complejo (jugadores habituales, organizadores de eventos, clientes corporativos), unificando el historial de turnos, eventos, métricas de asistencia/gasto y reutilización en Turnos, Eventos y Cupones.
- **Actores:** Administrador / operador del complejo (`complex_admin`).
- **Aislamiento multi-tenant:** Todo cliente pertenece a un `complex_id` con índice compuesto para búsqueda y ordenamiento eficiente.

---

## 2. Diagrama de Flujo y Actividad

```mermaid
flowchart LR
    LIST["CustomersListPage (/admin/customers)\nBúsqueda + filtro tipo/estado + sortBy/sortDir"] -->|"GET /api/v1/customers"| REPO["CustomerRepository\nAgregación sobre bookings y recurring_rules"]
    LIST -->|"Crear / Editar"| SHEET["CustomerFormSheet -> POST/PUT /api/v1/customers"]
    LIST -->|"Activar / Desactivar"| STAT["PATCH /api/v1/customers/{id}/status"]
    LIST -->|"Clic en cliente"| DET["CustomerDetailPage (/admin/customers/:id)"]
    DET -->|"GET /api/v1/customers/{id} + /history"| HIST["Detalle + timeline de turnos/eventos"]
```

---

## 3. Flujo Frontend ↔ Backend

### Frontend (`frontend/src/features/customers/`)
- **Rutas:**
  - `/admin/customers` → `CustomersListPage.tsx`: listado paginado con ordenamiento dinámico (`sortBy` / `sortDir`), filtros por tipo/estado y acceso a ficha individual.
  - `/admin/customers/:id` → `CustomerDetailPage.tsx`: ficha del cliente, métricas calculadas e historial filtrable por tipo de actividad (`activityType`).
- **Componentes:** `CustomerFormSheet.tsx` (alta/edición lateral).
- **Hooks y API:** `customersApi.ts`, `useCustomers.ts`.

### Endpoints API (`/api/v1/customers`)

| Método | Ruta | Auth | Propósito |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/v1/customers` | JWT | Listado paginado con búsqueda por texto, filtro por tipo/estado y ordenamiento whitelist |
| `GET` | `/api/v1/customers/{id:guid}` | JWT | Detalle de cliente con métricas agregadas |
| `GET` | `/api/v1/customers/{id:guid}/history` | JWT | Historial cronológico de actividades del cliente |
| `POST` | `/api/v1/customers` | JWT | Alta de cliente con validación de documento único por complejo |
| `PUT` | `/api/v1/customers/{id:guid}` | JWT | Modificación de datos personales, tipo y notas |
| `PATCH` | `/api/v1/customers/{id:guid}/status` | JWT | Activa o desactiva un cliente sin eliminar su historial |

---

## 4. Persistencia, Tablas y Restricciones (PostgreSQL)

- **Tabla principal:** `customers`, referenciada desde `bookings`, `events` y `coupon_customers`.
- **Migraciones (`MultiSport.Database.Migrations/Features/Customers/` y `Bookings/`):**
  - `202610171000_CreateCustomersTable.cs`
  - `202612121001_AlterCustomersTableAddTypeDocumentAndStatus.cs`
  - `202612122002_AddCustomerMetricsIndexOnBookings.cs`
  - `202612122003_AddCustomerMetricsIndexOnRecurringRules.cs`
  - `202612142105_AddComplexCreatedAtIndexOnCustomers.cs`

---

## 5. Reglas de Negocio e Invariantes Críticos

- **Unicidad de documento por complejo:** Si se informa `DocumentNumber` (DNI/CUIT/CUIL normalizado), `CustomerService` impide duplicados activos dentro del mismo complejo (`409 Conflict`).
- **Ordenamiento seguro:** `CustomerSortConstants.TryNormalizeSort` valida las columnas permitidas en servidor antes de construir el `ORDER BY`, evitando inyección SQL y devolviendo `400 Bad Request` ante valores inválidos.
- **Integridad referencial:** Los clientes con turnos o eventos asociados no se eliminan destructivamente (`ON DELETE RESTRICT` en FKs operativas); se inactivan mediante `is_active = false`.

---

## 6. Manejo de Errores y Cobertura de Pruebas

- `400 Bad Request`: parámetros de ordenamiento inválidos o validaciones de DTO.
- `404 Not Found`: cliente inexistente en el complejo.
- `409 Conflict`: documento duplicado dentro del mismo complejo.
- **Pruebas:** [CustomerIntegrationTests.cs](../../backend/MultiSport.Tests/Customers/CustomerIntegrationTests.cs), [CustomerSortingAndMetricsIntegrationTests.cs](../../backend/MultiSport.Tests/Customers/CustomerSortingAndMetricsIntegrationTests.cs).
