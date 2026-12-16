# Cupones de Descuento y Redenciones (`Coupons`)

## 1. Propósito, Actores y Alcance

- **Objetivo funcional:** Gestionar campañas promocionales con cupones de descuento porcentual o monto fijo, aplicables sobre turnos individuales (incluidos turnos puntuales dentro de tandas semanales), con control de vigencia, alcance multi-deporte, elegibilidad por cliente y auditoría de redenciones.
- **Actores:** Administrador u operador del complejo (`complex_admin`).
- **Aislamiento multi-tenant:** Códigos únicos y reglas aisladas por `complex_id`.

---

## 2. Diagrama de Flujo y Actividad

```mermaid
flowchart TD
    MGT["CouponsManagementPage (/admin/coupons)\nBloque Activo/Programado + Bloque Histórico"] -->|"Crear / Editar / Baja"| SHT["CouponFormSheet / CouponDetailSheet / CancelCouponSheet"]
    NEW["NewBookingSheet / BookingDetailSheet"] -->|"GET /api/v1/coupons/eligible"| ELG["Lista cupones aplicables"]
    NEW -->|"POST /api/v1/coupons/validate"| CALC["CouponPricingCalculator\nDescuento rápido -> Cupón (% múltiplo $100 o $ fijo)"]
    CALC --> CHK{"FinalPrice >= 0?"}
    CHK -->|"No (< 0)"| ERR["Bloqueado en UI y 400 en Backend"]
    CHK -->|"Si (>= 0)"| RED["INSERT coupon_redemptions (1er turno si es tanda)\n+ UPDATE bookings.coupon_discount_amount"]
    CAN["Al cancelar turno en Bookings"] --> REST["Libera redención y restaura cupo del cupón"]
```

---

## 3. Flujo Frontend ↔ Backend

### Frontend (`frontend/src/features/coupons/`)
- **Ruta:** `/admin/coupons` → `CouponsManagementPage.tsx`: listado paginado (10 por página) priorizando cupones **Vigentes** y **Programados**, seguidos del **Bloque Histórico** (Agotados, Caducados, Cancelados del más reciente al más antiguo).
- **Componentes laterales (Zero-Popup):** `CouponFormSheet.tsx`, `CouponDetailSheet.tsx`, `CancelCouponSheet.tsx` (baja definitiva en `Sheet` lateral).
- **Integración con Turnos:** Consumido en `NewBookingSheet.tsx` y `BookingDetailSheet.tsx`.
- **Hooks y API:** `couponsApi.ts`, `useCoupons.ts`.

### Endpoints API (`/api/v1/coupons`)

| Método | Ruta | Auth | Propósito |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/v1/coupons` | JWT | Listado paginado ordenado por estado operativo e histórico |
| `GET` | `/api/v1/coupons/eligible` | JWT | Filtra cupones aplicables según deporte, fecha/hora y cliente |
| `POST` | `/api/v1/coupons/validate` | JWT | Simula descuento exacto sobre monto previo y valida límites |
| `GET` | `/api/v1/coupons/{id:guid}` | JWT | Detalle completo del cupón e historial de redenciones |
| `POST` | `/api/v1/coupons` | JWT | Crea cupón general o exclusivo con vigencia, deportes y topes |
| `PUT` | `/api/v1/coupons/{id:guid}` | JWT | Edición segura (bloquea código, tipo y valor; no permite reducir topes bajo lo ya consumido) |
| `POST` | `/api/v1/coupons/{id:guid}/cancel` | JWT | Baja lógica/operativa definitiva registrando `cancelled_at` |

---

## 4. Persistencia, Tablas y Restricciones (PostgreSQL)

- **Tablas principales:** `coupons`, `coupon_sports`, `coupon_customers`, `coupon_redemptions`.
- **Columnas de precio en `bookings` (`202612141005`):** `original_price`, `quick_discount_percent`, `coupon_discount_amount`, `total_price`.
- **Migraciones (`MultiSport.Database.Migrations/Features/Coupons/` y `Bookings/`):**
  - `202612141001_CreateCouponsTable.cs`
  - `202612141002_CreateCouponSportsTable.cs`
  - `202612141003_CreateCouponCustomersTable.cs`
  - `202612141004_CreateCouponRedemptionsTable.cs`
  - `202612141005_AlterBookingsTableAddCouponPricingColumns.cs`
  - `202612142104_AddComplexRedeemedAtIndexOnCouponRedemptions.cs`

---

## 5. Reglas de Negocio e Invariantes Críticos

- **Orden acumulativo y piso cero (`CouponPricingCalculator`):** Primero se aplica el descuento rápido porcentual (`5/10/15/20%`, redondeado a `$100`); sobre ese subtotal se aplica el cupón (si es `%`, también redondeado a múltiplos de `$100`). Si `FinalPrice < 0`, la operación se rechaza (`IsValidNonNegative = false`).
- **Turnos bonificados al 100%:** Un cupón que deja `FinalPrice = 0` confirma el turno sin exigir pago monetario ni romper la integridad de `payments`.
- **Alcance sobre tandas semanales:** Al aplicar un cupón en la creación de una tanda semanal, solo se redime en el primer turno de la tanda; las ocurrencias futuras pueden recibir cupones de manera individual.
- **Restauración ante cancelación:** Si se cancela el turno asociado, la redención se revierte liberando el uso global/por cliente.

---

## 6. Manejo de Errores y Cobertura de Pruebas

- `400 Bad Request`: cupón vencido, agotado, fuera de deporte/cliente elegible, monto resultante negativo o intento de reducir límite por debajo del uso consumido.
- `404 Not Found`: cupón inexistente en el complejo.
- `409 Conflict`: código de cupón duplicado en el complejo.
- **Pruebas:** [CouponPricingAndValidationTests.cs](../../backend/MultiSport.Tests/Coupons/CouponPricingAndValidationTests.cs), [CouponIntegrationTests.cs](../../backend/MultiSport.Tests/Coupons/CouponIntegrationTests.cs).
