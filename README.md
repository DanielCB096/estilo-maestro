# Estilo Maestro

Software local para barberías y estéticas: agenda, cobro, comisiones y corte de
caja. Funciona **sin internet**, guarda todo en SQLite y usa el núcleo compartido
de SistemaMaestro para licencia, respaldos y reporte de salud.

## Qué resuelve

- Turnos del día por empleado, con cliente y servicio.
- Cobro en mostrador de servicios y productos, con ticket y folio.
- Comisión automática por empleado y servicio, con liquidación por periodo.
- Corte de caja con fondo, gastos, retiros y diferencia.
- Respaldo verificado, licencia offline y `health.json` para el panel del dueño.

## Reglas

- **Dinero en centavos enteros** en la base y en la API.
- La comisión se calcula por línea: servicio o producto, con su porcentaje.
- Una venta es atómica: si falta stock o un dato, no se guarda nada.
- Cobrar un turno lo marca como `atendido`.
- Un día solo puede tener un corte cerrado.
- La licencia **nunca bloquea**; solo avisa.

## Cómo ejecutar

```powershell
# Dependencias del front
cd EstiloFront
npm install
npm run build

# Servicio en http://127.0.0.1:5190
dotnet run --project src/EstiloService
```

Los datos van a `%LocalAppData%\EstiloMaestro\estilo.db`. Para usar otra carpeta:

```powershell
$env:Estilo__DatabasePath = "C:\datos\estilo.db"
dotnet run --project src/EstiloService
```

Para desarrollo del front con recarga:

```powershell
# Terminal 1
dotnet run --project src/EstiloService
# Terminal 2
cd EstiloFront
npm run dev
```

El proxy de Vite manda `/api` al servicio local.

## Primer arranque

Al abrir por primera vez, la app pide:

1. Nombre del negocio.
2. Nombre del dueño o encargado.
3. PIN de 4 a 8 dígitos.

Después abre el panel en el navegador automáticamente. El catálogo de ejemplo
es opcional; si no lo quieres, la app empieza vacía (sin empleados, servicios ni
productos de muestra) para que cargues los tuyos.

## Paquete de piloto

Para llevar a las visitas, sin publicar un release:

```powershell
./empaquetar-piloto.ps1
```

Genera `artifacts\piloto\EstiloMaestro-0.2.0-win-x64.zip` con el ejecutable,
el front, la guía rápida, la hoja de registro y `SHA256.txt`. Se copia a USB y se
instala acompañado. No se publica en GitHub hasta completar la validación.

## Publicar

```powershell
./publicar.ps1
./iniciar.ps1
```

`publicar.ps1` compila el front y publica el servicio en `artifacts\publish`.

## API

| Ruta | Uso |
|---|---|
| `GET /api/dashboard?date=` | Resumen del día |
| `GET/POST /api/clients` | Clientes y búsqueda |
| `GET /api/clients/{id}` | Historial de un cliente |
| `POST /api/products/{id}/restock` | Reponer stock |
| `GET /api/reports?from=&to=` | Reporte por periodo |
| `GET /api/reports/export?from=&to=` | Reporte en CSV |
| `GET/POST /api/appointments` | Agenda y alta de turnos |
| `POST /api/appointments/{id}/status` | Atendido |
| `POST /api/appointments/{id}/cancel` | Cancelar con motivo y responsable |
| `POST /api/sales` | Cobro atómico con comisión |
| `GET /api/commissions?from=&to=` | Comisiones por empleado |
| `POST /api/commissions/pay` | Liquidar un periodo (PIN) |
| `GET /api/cash?date=` | Resumen de caja |
| `POST /api/cash/movements` | Fondo, ingreso, gasto o retiro |
| `POST /api/cash/close?date=` | Cerrar el corte (PIN) |
| `GET /api/sales/{id}/ticket` | Ticket térmico de 32 columnas |
| `GET/POST /api/settings`, `POST /api/settings/pin` | Negocio y PIN |
| `GET /api/license`, `POST /api/license` | Estado e importación de licencia |
| `GET /api/health`, `GET /api/health/report` | Salud de la instalación |
| `GET/POST /api/backup` | Último respaldo y respaldo manual |

## Estructura

```text
src/EstiloService   ASP.NET Core + SQLite + API + front compilado
EstiloFront         React + Vite
tests               pruebas de reglas de negocio
third_party         SistemaMaestro.Core 0.4.0 (submódulo)
```

## Validación de campo

Antes de vender: 15 visitas y 4 preventas con $500 de anticipo. El material
imprimible está en `docs/validacion`:

```powershell
./docs/validacion/imprimir.ps1
```

## Estado

**Congelado en 0.6.0** hasta completar la validación de campo. No se agregan
funciones hasta tener **2 preventas de $500** cobradas. Ver
`docs/validacion/bitacora-5-visitas.md`.

**0.6.0** — configuración inicial, agenda sin empalmes con recordatorios, clientes
con historial, cobro con descuento y propina, comisiones, caja con PIN, reposición,
reportes, cancelación con motivo, respaldo diario y recuperación de PIN. Pendiente:
multi-estación, instalador y piloto.

## Privacidad

Todo queda en el equipo del negocio. No hay nube, telemetría ni envío de datos.
El reporte de salud no incluye clientes, ventas ni montos.
