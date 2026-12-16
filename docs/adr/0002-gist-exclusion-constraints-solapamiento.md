# Prevención de solapamientos horarios mediante PostgreSQL GiST Exclusion Constraints

Decidimos delegar la garantía definitiva de no superposición de canchas en el motor **PostgreSQL** mediante la restricción de exclusión `EXCLUDE USING GIST` (`exc_bookings_no_overlap` sobre `court_id WITH =, time_range WITH &&`) para reservas activas, partidos de torneo agendados y bloqueos de eventos, capturando la excepción `PostgresException` (`SqlState == "23P01"`) y mapeándola a `409 Conflict` RFC 7807.

## Contexto y trade-off

Las reservas regulares, tandas semanales, eventos multi-cancha y programación de partidos de torneo pueden ejecutarse en paralelo desde distintas pestañas o sesiones. Confiar exclusivamente en validaciones `SELECT` previas a nivel aplicación genera condiciones de carrera (*TOCTOU*) ante inserciones simultáneas en el mismo rango horario.

## Opciones consideradas

- **Validación previa solo en C# o locks pesimistas por cancha:** Más frágil ante concurrencia o requiere serializar artificialmente transacciones completas en código de aplicación.
- **GiST `tstzrange` Exclusion Constraint en PostgreSQL (elegida):** Garantiza atomicidad a nivel motor de base de datos sin importar qué slice (`Bookings`, `Events` o `Tournaments`) inserte o reprograme el registro en `bookings`.

## Consecuencias

- La extensión `btree_gist` es requisito obligatorio de infraestructura (habilitada en `01-init.sql` y en la migración inicial `202610011601`).
- Todo flujo de agendamiento (`Bookings`, `Events`, `Tournaments`) materializa su ocupación en la tabla `bookings` usando `tstzrange` con estados ocupantes, dejando que `GlobalExceptionHandler` y los servicios traduzcan `23P01` a un error legible de conflicto horario (`409 Conflict`).
