# Modelo financiero canónico e inmutabilidad de pagos (append-only)

Decidimos que todas las tablas de movimientos monetarios del sistema (`payments`, `event_payments`, `tournament_payments`) sean estrictamente **append-only** (sin borrado físico ni lógico `DELETE`), registrando anulaciones o devoluciones como filas de reembolso con monto negativo (`refund`), y unificando el cálculo de métricas en `Statistics` mediante un modelo financiero canónico entre caja percibida y facturación devengada.

## Contexto y trade-off

En un complejo deportivo conviven señas parciales, cobros de saldo en cancha, reprogramaciones, cancelaciones con retención o devolución de seña, cuotas de inscripción a torneos, pagos de partidos y señas de eventos. Permitir editar o borrar filas históricas de pago destruiría la conciliación de caja y alteraría cierres pasados al aplicar descuentos o cancelaciones posteriores.

## Consecuencias

- Ninguna operación puede ejecutar `DELETE` o `deleted_at` sobre registros financieros (`AGENTS.md` Regla 9); los ajustes siempre generan un nuevo asiento contable con marca temporal UTC y `created_by`.
- El módulo `Statistics` consulta directamente las fuentes canónicas (`payments`, `event_payments`, `tournament_payments` y totales contratados netos de descuentos/cupones) garantizando que la suma por módulo coincida con el consolidado general de caja.
