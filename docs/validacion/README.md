# Kit de validación — Estilo Maestro

Material para las 15 visitas a barberías y estéticas antes de invertir en ventas.

## Archivos

| Archivo | Uso |
|---|---|
| `guion-entrevista.html` | Guion de 15 minutos, imprimible |
| `hoja-preventa.html` | Hoja de preventa con anticipo de $500, imprimible |
| `registro-visitas.md` | Tabla para capturar las 15 visitas |

Abrir los HTML con doble clic o:

```powershell
./imprimir.ps1
```

## Reglas de la visita

1. Ir en horario valle (11:00–14:00), sin clientes esperando.
2. Hablar con el dueño o encargado, no con un empleado.
3. No regalar licencias: la preventa lleva anticipo.
4. No prometer reservas en línea, WhatsApp automático ni app para estilistas.
5. Registrar la objeción textual, no la interpretación.

## Meta

- **4 preventas de $500** en 15 visitas.
- **8 de 15** describen una pérdida concreta por comisiones o caja.
- **3 de 5** usan la demo sin que se les pida.

Si no se cumple, no se invierte en MSI ni en más funciones. Se congela el
producto y se vuelve a confianza operativa o a vender POSale/Centro Fit.

## Demo

Antes de salir:

```powershell
cd C:\proyectos\estilo-maestro
./iniciar.ps1
```

La base de demostración ya trae cinco servicios, tres productos y dos empleados.
Crear un turno, cobrarlo con un producto y mostrar la comisión y el corte.

## Después de cada visita

- Llenar `registro-visitas.md`.
- Guardar la hoja de preventa firmada o la foto del comprobante.
- Anotar si pidieron algo que el MVP no tiene; no prometerlo.
