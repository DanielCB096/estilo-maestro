# AGENTS.md — Estilo Maestro

## Reglas

- Responde y documenta en **español (México)**. Código en inglés; interfaz en español.
- Rama por tarea; no trabajes sobre `main` sin necesidad.
- **Dinero en centavos enteros**. Nunca uses `double` para dinero.
- La venta es **atómica**: venta, líneas, stock y turno en una sola transacción.
- La comisión se calcula por línea y se congela en la venta.
- La licencia **nunca bloquea**; solo avisa.
- El PIN se guarda con PBKDF2-SHA256; nunca en texto plano.
- No hay nube, telemetría, multi-sucursal ni CFDI.
- No publiques releases ni binarios en GitHub hasta cerrar la validación; el piloto va por USB.
- **Producto congelado en 0.6.0.** No agregues funciones hasta tener 2 preventas de $500. Solo se corrigen bloqueos que impidan demo, instalación o uso.
- No dupliques el contrato de salud: vive en `third_party/sistema-maestro-core`.
- Antes de commit: `dotnet test EstiloMaestro.slnx -c Release` y
  `npm run build` en `EstiloFront`.

## Estructura

- `src/EstiloService`: API, SQLite y reglas.
- `EstiloFront`: React.
- `tests`: pruebas de reglas.
- `third_party`: núcleo compartido.

## Estado

0.6.0 — MVP de barbería/estética. Pendiente PIN, recordatorios, MSI y piloto.
