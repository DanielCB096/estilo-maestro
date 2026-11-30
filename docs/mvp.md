# MVP de Estilo Maestro

**Versión:** 0.6.0
**Fecha:** 2026-11-30
**Alcance:** barberías y estéticas con 4–8 estaciones y PC en recepción.

## Primer arranque

- Modal de configuración: negocio, dueño/encargado y PIN.
- El catálogo de ejemplo es opcional; si se desactiva, se borran los datos de muestra.
- El servicio abre el navegador, evita una segunda instancia y avisa si el puerto está ocupado.

## Flujo diario

1. Recepción abre **Agenda** y registra los turnos del día.
2. Al terminar el servicio, **Cobrar** desde el turno o desde el carrito.
3. El cobro congela precio y comisión; si es producto, descuenta stock.
4. **Comisiones** muestra lo vendido y lo que se debe a cada empleado.
5. **Caja** registra fondo, gastos y retiros; al final se cierra el corte.
6. **Ajustes** importa licencia, crea respaldo y administra el catálogo.

## Reglas de dinero

- Todo en centavos enteros.
- Comisión por línea: `importe × porcentaje`, redondeado al centavo más cercano.
- Servicio: cantidad 1 por venta.
- Producto: cantidad libre, limitada por stock.
- La venta es atómica y no se puede vender sin stock.

## Comisiones

- Reporte por rango de fechas.
- Liquidar registra el pago del pendiente del periodo.
- No bloquea el cobro si hay comisiones pendientes.

## Caja

- Esperado = fondo + ingresos + ventas en efectivo − gastos − retiros.
- Solo las ventas en efectivo entran al efectivo esperado.
- Un día solo puede tener un corte; la diferencia se guarda con observaciones.

## PIN y ticket

- El PIN de dueño se configura en Ajustes y se guarda con PBKDF2-SHA256.
- Se pide para cerrar el corte y para liquidar comisiones.
- El ticket es de 32 columnas, con el nombre del negocio configurable.
- Se imprime desde el navegador con `Ctrl+P` o el botón Imprimir.
- Las ventas del día se pueden reimprimir desde Caja.

## Agenda

- No permite dos turnos empalmados del mismo empleado; usa la duración del servicio.
- Cancelar exige motivo y responsable; el turno libera el horario.

## Descuento y propina

- Se capturan en pesos al cobrar; el total se ajusta.
- La comisión se calcula sobre el importe neto (después del descuento).
- La propina no genera comisión y sí entra al total.
- El ticket muestra subtotal, descuento, propina y total.

## Recordatorios

- La agenda muestra el próximo turno y resalta cuando faltan 15 minutos o menos.
- Se pueden activar avisos del navegador; se disparan a 10 minutos si la pestaña está abierta.

## Recuperación de PIN

- Al configurar se muestra un código de 8 dígitos, una sola vez.
- Con el código se restablece el PIN sin llamar a soporte.
- El código se guarda con PBKDF2; se puede regenerar con el PIN actual.

## Respaldo

- Al abrir se crea un respaldo si no hay uno del día.
- El respaldo manual sigue disponible; ambos se verifican.

## Clientes

- Alta con nombre, teléfono y notas; el teléfono no se repite.
- Búsqueda por nombre o teléfono sin acentos.
- Historial con turnos, visitas pagadas, total y últimas ventas.
- Turnos y ventas se ligan al cliente; el nombre se toma del registro.

## Inventario

- Reposición con cantidad y motivo; queda movimiento de stock.
- Venta descuenta stock y registra el movimiento.
- Aviso de stock bajo cuando quedan 3 o menos.

## Reportes

- Rango de fechas con totales, ticket promedio y métodos de pago.
- Desglose por empleado, servicio y día.
- Exportación CSV.

## Núcleo

- Licencia offline RSA-PSS para el producto `estilo`; nunca bloquea.
- Respaldo con `PRAGMA integrity_check`.
- `health.json` con producto, versión, esquema, licencia y respaldo.
- Copia publicada en `%ProgramData%\SistemaMaestro\health\estilo.json`.

## Hallazgos de la instalación

- Sin catálogo, Agenda y Cobrar muestran una guía para agregar el primer servicio.
- El turno exige un servicio activo.
- Ajustes muestra estados vacíos en empleados, servicios y productos.

## Pendiente para 0.7.0

- Recordatorio local de turnos (sin API de WhatsApp).
- Varias estaciones en la misma PC o tablet, sin nube.
- Recuperación de PIN olvidado con procedimiento de soporte.
- Probar el ticket en una impresora térmica física.
- MSI, icono y firma de código.
- Validación de campo: 15 visitas y 4 preventas con anticipo.
