# Combustible por camión

Primer paso del control de gastos: la oficina registra cada carga de combustible
de cada camión. Todos los endpoints requieren Bearer JWT con rol `Admin`:
401 sin autenticación, 403 sin permiso, 404 si el camión (o la carga) no existe
y 400 ante datos inválidos.

Son del módulo extra **`control`** (`MODULES`), igual que Control de vehículos y
Estadísticas: en una instalación sin ese módulo responden 403 con
`type: "module-disabled"`, y el panel no muestra **Gastos → Combustible**.

## Capacidad del tanque

`PUT /api/vehicles/{id}/fuel-tank` → 204

```json
{ "capacityLiters": 60 }
```

Litros que entran en el tanque, mayor que 0 y hasta 2000, con hasta dos
decimales. `null` la borra. Se lee en `fuelTankCapacityLiters` de
`GET /api/vehicles` y `GET /api/vehicles/{id}`; es `null` hasta que se carga.

## Registrar una carga

`POST /api/vehicles/{id}/fuel-loads` → 200 con el id de la carga

```json
{
  "fueledOn": "2026-12-04",
  "liters": 35.5,
  "totalCost": 52000,
  "kilometers": 100450,
  "isFullTank": true,
  "notes": "YPF, ticket 0012"
}
```

| Campo | Obligatorio | Regla |
|---|---|---|
| `fueledOn` | sí | Día de la carga (`YYYY-MM-DD`). No puede ser posterior a hoy en hora de Argentina. |
| `liters` | sí | Mayor que 0 y hasta 2000, dos decimales. Si el camión tiene capacidad, no puede superarla. |
| `totalCost` | no | Lo que se pagó. No negativo, dos decimales. |
| `kilometers` | no | Km del tablero al cargar. No negativo. No se compara con el km del sistema. |
| `isFullTank` | no (`false`) | Lo declara quien cargó: se llenó hasta que cortó el surtidor. |
| `notes` | no | Hasta 250 caracteres; se guarda sin espacios sobrantes y vacío pasa a `null`. |

Queda registrado qué usuario la cargó y cuándo.

## Historial

`GET /api/vehicles/{id}/fuel-loads?from=2026-12-01&to=2026-12-31` → 200

`from` y `to` son opcionales e inclusivos (`from <= to`). Sin fechas trae todo.
Orden: de la más nueva a la más vieja; el mismo día, la última registrada primero.

```json
[
  {
    "id": "6f0c…",
    "fueledOn": "2026-12-04",
    "liters": 35.5,
    "totalCost": 52000,
    "kilometers": 100450,
    "isFullTank": true,
    "notes": "YPF, ticket 0012",
    "registeredAt": "2026-12-04T17:40:12Z",
    "registeredByName": "admin"
  }
]
```

## Anular una carga

`DELETE /api/vehicles/{id}/fuel-loads/{fuelLoadId}` → 204

Para cargas registradas por error. Es borrado lógico: la fila queda en la base
con `IsDeleted` y `DeletedAt` y deja de aparecer en el historial. Con el id de
otro camión responde 404. No hay edición: se anula y se vuelve a cargar.

## Consumo: qué se puede calcular y qué no

El sistema no sabe cuánto combustible hay en el tanque. Por eso el consumo se
mide **de tanque lleno a tanque lleno**: entre dos cargas con `isFullTank`, los
litros cargados después de la primera (incluida la segunda) son lo que el camión
gastó en los km entre ambas. Sin tanques llenos solo sirve el promedio de un
período largo, con un error de hasta una capacidad de tanque.

Este cálculo todavía no está expuesto: por ahora solo se registran los datos.
