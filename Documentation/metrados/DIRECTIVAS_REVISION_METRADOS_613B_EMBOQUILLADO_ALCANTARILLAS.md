# Directivas para metrar emboquillado de piedra en alcantarillas (613.B)

Partida: `613.B EMBOQUILLADO DE PIEDRA f'c=175kg/cm2 +30%PM`. Unidad: m³. Vale para la entrada y la salida de alcantarillas de concreto (MC) y de tubería metálica corrugada (TMC).

Se rigen por `DIRECTIVAS_GENERALES_METRADOS.md`. El corte y el relleno del mismo emboquillado van en `DIRECTIVAS_REVISION_METRADOS_501E_502A_CORTE_RELLENO_ALCANTARILLAS.md`. Documento vivo. Historial al final.

## 1. Regla general

- El área se mide en la **misma sección longitudinal** del corte y relleno, por separado en la entrada y en la salida.
- **Volumen = área de la sección × ancho total + sardineles × longitud del sardinel.**
- El área es la losa completa con su uña y sus gradas. Se cierra en la cara del alero, de la caja receptora o del muro.
- El ancho es el de la piedra, con los sardineles incluidos. **No lleva sobreancho de excavación.**
- No se cuenta solo la uña: en un emboquillado recto es cerca de la séptima parte del área.

| Zona | Área | Partida |
|---|---|---|
| Emboquillado o canal de entrada | A14 | 613.B |
| Emboquillado de salida | A15 | 613.B |
| Losa escalonada de poza al pie de muro | A15 | 613.B, en muros |
| Paredes de ese emboquillado | A16 | 613.B, en muros |

El número 13 no se usa: fue el relleno bajo la base.

## 2. Medidas fijas del diseño tipo

Medidas en los sólidos de la planta. Si el plano tipo cambia, se vuelven a medir.

| Medida | Valor |
|---|---|
| Espesor de la losa | 0.30 m |
| Uña final | 0.15 m² (0.30 × 0.50 m bajo la losa) |
| Cada grada | 0.09 m² más de sección |
| Sardineles | 0.12 m² (dos de 0.20 × 0.30 m sobre la losa) |
| Canal de caja receptora | Fondo de 0.90 m, uña de 0.09 m² y dos paredes de 0.45 m² en total |
| Poza | Losa de 3.60 m de ancho y dos paredes de 0.20 m |

**Longitud del sardinel = longitud del trazo superior del emboquillado.** Se dibuja en cada extremo una polilínea abierta sobre la cara de arriba de la losa, desde la estructura hasta el borde final, y se mide con sus gradas e inclinaciones. Va en la capa `00-EMBO-SARD`, con su longitud escrita bajo el rótulo del área.

- En el canal de caja es la longitud de sus paredes. En la poza se dibuja sobre la losa escalonada, pero sus paredes se miden con el área 16.
- Para el total de sardineles lineales, cada emboquillado lleva dos.
- No calcular la longitud como (área − uña − gradas) / espesor: falla cuando la uña es menor o una grada no tiene la altura usual.

## 3. Ancho total

| Elemento | Ancho (m) |
|---|---|
| TMC 48", todos los casos | 4.42 |
| MC 1.0 × 1.0 | 3.40 |
| MC 1.5 × 1.0 | 4.90 |
| MC 2.0 × 1.0 y 2.0 × 2.0 | 5.40 |
| MC 2.5 × 2.0 | 5.90 |
| MC 3.0 × 2.0 | 6.40 |
| MC 4.0 × 2.0 | 7.60 (interpolado, sin planta) |
| MC 5.0 × 2.0 | 8.80 |
| MC 5.0 × 2.5 | 9.40 |
| MC 5.0 × 3.0 | 10.80 |
| MC 5.8 × 3.5 | 11.80 |

En MC, **si la salida termina en un muro y no tiene aleros, el ancho se mide en la planta**: el emboquillado sale recto y suele ser más angosto que el del tipo. Ese ancho vale también para el corte, el relleno y el encauzamiento de esa salida.

## 4. Casos

| Caso | Sección | Volumen de ejemplo |
|---|---|---|
| Recto | Losa y uña | 1.05 × 4.42 + 0.12 × 3.00 = 5.00 m³ |
| Canal de caja receptora | Losa de 1.00 m y uña corta | 0.39 × 0.90 + 0.45 × 1.00 = 0.80 m³ |
| Una grada | Lo común: baja 0.50 m | 1.20 × 4.42 + 0.12 × 3.20 = 5.69 m³ |
| Dos gradas | Lo común: baja 1.00 m | 1.42 × 4.42 + 0.12 × 3.63 = 6.71 m³ |
| Salida en muro (MC 5.0 × 2.5) | Igual, con el ancho de la planta | 1.42 × 7.94 + 0.12 × 3.63 = 11.71 m³ |
| Poza al pie de muro | Losa escalonada y paredes | 1.08 × 3.60 + 1.64 × 0.40 = 4.54 m³, en muros |

- Las paredes de la poza se miden entre su línea superior y la cara de arriba de la losa escalonada.
- El concreto de la poza y el solado bajo la losa no son 613.B.
- Si un extremo no tiene emboquillado dibujado, queda sin área y la partida pasa a `REVISAR`.

## 5. Dibujo

- Áreas en `05-ATMC-EMBO-14_EMB_ENT`, `05-ATMC-EMBO-15_EMB_SAL` y las mismas con `05-AMC-`. En muros, `05-MCA-EMBO-15_EMB_SAL` y `05-MCA-EMBO-16_PARED`.
- Hatch en capas aparte (`00-EMBO-…`), para que una suma de áreas por capa no cuente dos veces.
- Rótulo con el área, la partida y el ancho, bajo la losa y sin pisar los de corte y relleno.
- El dibujo de criterios lleva una lámina con los seis casos, el corte transversal, los anchos por tipo y las notas.

## 6. Controles

| Control | Acción |
|---|---|
| Vértices de la sección: 6 = recto, 13 o 14 = una grada, 20 = dos gradas | Otro número: revisar el dibujo antes de calcular |
| Longitud del trazo | Lo común es 3.00 m en recto, 3.21 m con una grada y 3.62 m con dos |
| Fórmula contra el sólido 3D de la planta | Diferencia menor de 0.5 % en recto y gradas |
| Número de gradas distinto en planta y sección | Manda la sección y se anota |
| Emboquillado que no está en la planta | Ancho del tipo y se anota |
| Poza que no está en la planta | Ancho de las otras y `REVISAR` |
| Área del recinto contra su rótulo | 0.02 m² |

## 7. Pendiente de definir

- Un metrado anterior del mismo tipo usa como ancho de la uña 4.02 m, sin sardineles. Con 4.42 m salen 0.06 m³ más por extremo. En la planta la uña ocupa todo el ancho.

## Historial

- 2026-12-28: versión inicial, a pedido del usuario. Reglas deducidas de un metrado anterior y comprobadas con los sólidos de la planta en 328 alcantarillas.
