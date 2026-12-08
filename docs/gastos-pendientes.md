# Gastos: tareas pendientes

Rama `control-de-gasto` en GMSoft-BE y GMSoft-FE, subida a GitHub el 2026-12-08.
No se mergea a `main` (que publica en producción) hasta que se decida.

## Hecho

- [x] Base de datos: `Vehicles.FuelTankCapacityLiters` y tabla `VehicleFuelLoads`
  (migración `VehicleFuelLoads`). Commit `45d5deb` (BE).
- [x] API de combustible: capacidad del tanque, registrar, listar y anular cargas.
  Ver [vehicle-fuel.md](vehicle-fuel.md). Commit `211ed63` (BE).
- [x] Pantalla **Gastos → Combustible** (`/panel/combustible`): tarjeta por camión con
  capacidad, nueva carga e historial (Lleno / Parcial / Poca carga). Solo con el
  módulo `control`.

## Para cerrar el combustible

- [ ] Prueba manual completa de la pantalla (la hace Gabriel).
- [ ] Revisar datos de prueba en la base local: Ranger quedó con 60 L de capacidad
  (puesto en las pruebas) y la carga de 45,5 L quedó anulada.
- [ ] Sumar los endpoints de combustible a la suite HTTP de `tools/e2e`.
- [ ] Registrar **quién anuló** una carga. Hoy el borrado lógico guarda cuándo
  (`DeletedAt`), pero no quién.
- [ ] Ver las cargas anuladas (historial de anulaciones), como "Bajadas" en Carga.

## Decisiones pendientes

- [x] **Plan:** el control de gastos es del módulo extra **`control`**. Endpoints con
  `[RequiresModule]`, y en el panel el menú y la ruta solo aparecen con el módulo.
- [ ] **Tolerancia sobre la capacidad:** hoy se rechaza cargar más litros que la
  capacidad. Se pospuso aceptar un margen (por ejemplo 5 %) por el caño de carga.
- [ ] **"Poca carga":** hoy es menos de 1/4 del tanque sin llenarlo
  (`LOW_LOAD_FRACTION` en `fuelLoads.ts`). Confirmar el límite.
- [ ] **Editar una carga:** hoy se anula y se vuelve a cargar. ¿Hace falta editar?

## Próximos pasos del combustible

- [ ] **Consumo (km/l)** de tanque lleno a tanque lleno: endpoint y vista por camión.
  Sin tanques llenos, promedio del período con su margen de error.
- [ ] **Resumen por período:** litros y plata por camión y por mes, y total de la flota.
- [ ] **Precio por litro** calculado (costo ÷ litros) para ver subas o cargas raras.
- [ ] **Control de km:** avisar si el km de una carga es menor que el de la anterior o
  muy distinto del km del sistema (`CurrentKilometers`).
- [ ] **Alertas** de consumo anormal (posible robo o dato mal cargado).
- [ ] **Foto del ticket** adjunta a la carga.
- [ ] ¿Que el **chofer** registre la carga desde el celular, y la oficina la revise?

## Otros gastos (a definir)

- [ ] Definir qué otros gastos se controlan, por ejemplo mantenimiento y service,
  cubiertas, seguro, patente, VTV, peajes y gastos generales.
- [ ] Decidir el diseño: una tabla de gastos con **categoría** (y opcionalmente camión)
  o una tabla por tipo, como la de combustible.
- [ ] Pantalla de gastos generales y un resumen mensual de todos los gastos.
- [ ] Vencimientos (seguro, VTV, service por km) con aviso en Alertas.

## Antes de subir

- [ ] Que pasen todos los tests de BE (unitarios e integración) y de FE
  (`npm test`, `npm run lint`, `npm run arch`, `npm run build`).
- [ ] Actualizar el manual de usuario con la pantalla de Combustible.
- [ ] Push, PR y merge a `main`, solo cuando Gabriel lo indique. La migración se
  aplica sola al arrancar la API en producción.
