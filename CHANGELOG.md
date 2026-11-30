# Changelog

## Sin publicar

- 0.6.0 congelado para validación de campo.
- No se implementan historial multi-día, descuento con PIN ni multi-estación.
- Se reanuda con 2 preventas de $500; bitácora de 5 visitas en `docs/validacion`.


## 0.6.0 — 2026-11-30

- Descuento y propina por venta; la comisión se calcula sobre el neto y el ticket los muestra.
- Recordatorio del próximo turno en la agenda y avisos opcionales del navegador.
- Código de recuperación de 8 dígitos para restablecer el PIN; se muestra una sola vez.
- Esquema v5; 35 pruebas.


## 0.5.0 — 2026-11-30

- Respaldo automático diario al abrir; no duplica el del mismo día.
- Validación de empalme de turnos por empleado según la duración del servicio.
- Cancelar turno exige motivo y quién cancela; queda visible en la agenda.
- Esquema v4; 30 pruebas.


## 0.4.0 — 2026-11-30

- Clientes con teléfono, notas, visitas, total y historial de ventas.
- Turnos y ventas se pueden ligar a un cliente registrado.
- Reposición de stock con motivo y aviso de stock bajo (≤ 3).
- Reportes por rango: totales, ticket promedio, empleados, servicios y días; CSV.
- Esquema v3; 24 pruebas.


## 0.3.1 — 2026-11-30

- Instalación limpia sin catálogo de ejemplo: se borran los datos de muestra.
- Guía en Agenda y Cobrar cuando no hay servicios; el turno exige servicio.
- Estados vacíos en Ajustes.


## 0.3.0 — 2026-11-30

- Configuración inicial guiada: negocio, dueño y PIN; opción de catálogo de ejemplo.
- Al abrir, el servicio lanza el navegador y evita una segunda instancia.
- Mensaje claro si el puerto 5190 está ocupado; favicon propio.
- 17 pruebas.


## Sin publicar

- Paquete de piloto por USB: ejecutable autocontenido, guía rápida, registro y SHA-256.
- Sin release público ni MSI hasta completar 15 visitas y 4 preventas.


## 0.2.0 — 2026-11-30

- PIN de dueño con PBKDF2-SHA256 para cerrar caja y liquidar comisiones.
- Ticket térmico de 32 columnas, con nombre del negocio configurable e impresión.
- Lista de ventas del día con reimpresión de ticket.
- Esquema v2 con tabla de configuración; 15 pruebas.


## Sin publicar

- Kit de validación: guion de entrevista, hoja de preventa y registro de 15 visitas.


## 0.1.1 — 2026-11-30

- Quita CORS innecesario: el front se sirve desde el mismo origen y Vite usa proxy.


## 0.1.0 — 2026-11-30

- Agenda del día por empleado, con alta, atendido y cancelado.
- Cobro atómico de servicios y productos, con folio y ticket.
- Comisión por línea, reporte por periodo y liquidación.
- Caja con fondo, ingresos, gastos, retiros y corte con diferencia.
- Licencia offline, respaldo verificado y `health.json` publicados al panel.
- 10 pruebas de reglas; núcleo 0.4.0.
