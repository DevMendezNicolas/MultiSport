# Vertical Slice Architecture y Dapper explícito en el backend

Para la API .NET 8 de MultiSport decidimos estructurar cada módulo funcional como un **Vertical Slice** autocontenido bajo `backend/MultiSport.Api/Features/<Domain>/` (con `Endpoints/`, `Services/`, `Repositories/`, `Models/`) y acceder a PostgreSQL mediante **Dapper** con consultas SQL parametrizadas explícitas (`CommandDefinition`) y extensiones/mapeadores puros, descartando Controladores MVC globales, repositorios genéricos, Entity Framework Core y AutoMapper.

## Contexto y trade-off

Cada dominio del sistema (turnos con franjas horarias y cupones, torneos con fixtures y suspensiones, estadísticas financieras agregadas) requiere SQL específico de PostgreSQL (`tstzrange`, CTEs, `FILTER`, transacciones multi-tabla y `unaccent`) cuya eficiencia y legibilidad se degradan bajo ORMs con *change tracking* y abstracciones genéricas compartidas.

## Opciones consideradas

- **Capas horizontales clásicas + EF Core + AutoMapper:** Acelera CRUDs simples pero introduce acoplamiento entre módulos en `Services/` y `Repositories/` globales, oculta el SQL real generado y complica consultas analíticas o constraints específicos de PostgreSQL.
- **Vertical Slice + Dapper explícito (elegida):** Mantiene cada feature aislada, evita efectos colaterales entre dominios, garantiza SQL auditable y tipado de entrada/salida con `record` inmutables.

## Consecuencias

- Todo nuevo feature debe crear sus propias interfaces `IService` / `IRepository` registradas con ciclo `Scoped` en `Program.cs`.
- Prohibido crear `Controllers/`, carpetas globales de `Services/`/`Repositories/`, usar `AutoMapper` o interpolar variables en SQL.
- El mapeo de columnas `snake_case` a propiedades `PascalCase` recae en `DefaultTypeMap.MatchNamesWithUnderscores = true` y los `TypeHandler` registrados en `Common/DapperTypeHandlers.cs`.
