# Turn of Blood — auditoría previa de Hospital V3

Fecha de auditoría: 2026-11-01.  Alcance: las escenas y los generadores V1/V2 se conservan; este documento no trata las referencias como planos ni como texturas para el juego.

## Evidencia inspeccionada

- `Referencias/Mejoras/m1.png`: escalera vista desde el descanso inferior.
- `Referencias/Mejoras/m2.png`: vista lateral/superior del mismo núcleo.
- `Referencias/Mejoras/m3.png`: vista bajo una losa/descanso en el núcleo.
- `Referencias/Mejoras/mejoras.mp4`: procesado con FFmpeg portable. Duración: **78,7 s**. Se extrajeron 26 fotogramas cronológicos, uno aproximadamente cada tres segundos, en `Referencias/Mejoras/Fotogramas/frame_000.png` a `frame_025.png`. `contact_sheet.png` reúne la secuencia para auditoría rápida.

## Diagnóstico visual preliminar

| Evidencia | Problema observado | Impacto jugable / arquitectónico | Corrección V3 propuesta |
|---|---|---|---|
| m1 | El primer tramo lleva visualmente a una masa oscura de losa; los peldaños, descansos y acceso siguiente no se leen como una secuencia continua. Barandillas sin terminación clara. | El jugador no puede anticipar la ruta, puede colisionar contra geometría o interpretar el tramo como cerrado. | Núcleo de escalera de dos tramos con un descanso completo, desembarco a nivel de cada losa, hueco único que atraviesa todos los niveles, barandillas continuas y señalización de piso. |
| m2 | Grandes planos de techo/losa se superponen al área de circulación; hay aristas abiertas y ausencia de cierre de caja de escalera. | Riesgo de golpe de cabeza/techo, caída por borde y navegación confusa. | Validar volumen libre de la cápsula del CharacterController más margen, construir muros perimetrales y guardas físicas alrededor del vacío. |
| m3 | Cámara bajo una losa, sombras casi negras y masas sin detalle. No se distingue límite entre escalera, estructura y techo. | La ruta puede quedar bloqueada y el jugador pierde orientación; el terror se vuelve ilegibilidad técnica. | Separar techo, losa y escalera, usar luz de emergencia y contraste de canto de peldaño sin eliminar el tono oscuro. |
| V2, inspección de código | La escalera V2 se compone de cubos altos que se solapan por debajo de los peldaños; los descansos no se validan mediante una prueba física de recorrido. | Compilar no demuestra que una cápsula pueda subir/bajar todos los niveles. | Generador V3 con elevaciones de superficie explícitas, hueco continuo, pruebas editoriales de raycast/solapamiento y una ruta de prueba documentada. |

## Diagnóstico cronológico del vídeo

| Tiempo aproximado | Evidencia | Hallazgo |
|---|---|---|
| 0–12 s | Fachada, plaza y acceso exterior | El edificio se lee como una colección de planos/cajas: pórtico y cristales no definen una entrada inequívoca; la plaza exterior carece de jerarquía de peatón, estacionamiento y ambulancia. |
| 15–18 s | Vista inicial de vestíbulo | Recepción reducida a isla de cubos, sin zona de cola, directorio, señalización departamental, estaciones de trabajo ni sala de espera claramente separada del paso. |
| 21–30 s | Aproximación a la escalera | El tramo inferior no comunica visualmente con un desembarco; hay grandes planos de losa sobre/ante la ruta. No se puede demostrar continuidad física mediante esta toma. |
| 30–42 s | Pasillos y puertas | Pasillos extremadamente vacíos, puertas sin marco/lectura departamental, paredes sin rodapié ni protección clínica y extremos oscuros sin hito de orientación. |
| 45–60 s | Recorrido interior cercano | Puertas y mostradores aparecen como planos/cubos aislados. Hay ausencia de falsos techos, retícula de luminarias, estaciones clínicas y mobiliario que comunique función sanitaria. |
| 63–75 s | Regreso hacia vestíbulo/exterior | Se mantiene iluminación plana y azulada; el espacio no conduce al jugador entre recepción, seguridad, emergencias y las conexiones verticales. |

Por ello V3 no reutilizará el núcleo físico de escaleras V2. Tendrá rampas de colisión continuas con escalones visuales, descansos planos y desembarcos que tocan la losa de cada nivel; se validarán con cápsulas de la misma altura/radio que Mateo.

## Auditoría del código actual

- `HospitalPrototypeGenerator.cs`: modularidad básica útil, pero pisos y divisiones son principalmente cubos largos; la escalera está en una bahía de habitaciones y no tiene una validación de ruta. La recepción y los equipos son de baja fidelidad.
- `HospitalV2Generator.cs`: introduce un hueco de 12 x 18 m y dos tramos, pero los peldaños se generan como sólidos verticales desde el nivel inferior. Es adecuado como prototipo, no como núcleo arquitectónico final, y coincide con las obstrucciones que muestran las capturas.
- `HospitalFirstPersonController.cs`: usa `CharacterController` e Input System correctamente como base. V3 debe respetar su radio, altura, `stepOffset` y `slopeLimit` al generar escaleras/puertas.
- `HospitalDoor.cs`: suficiente como puerta de prototipo; V3 debe añadir marco, hoja, espacio de giro y no ubicar mobiliario dentro de su barrido.

## Criterios de rediseño sanitario aplicados a un escenario ficticio

1. **Acceso y recepción.** Un punto de bienvenida claramente visible debe conectar con el pasillo principal, ascensores/escaleras y la orientación del visitante. La espera se coloca fuera de la trayectoria de paso, con asientos, directorio y señalización.
2. **Circulación.** Los pasillos se mantienen libres de carros, bancas y mobiliario fijo; los departamentos se distinguen con hitos, color y señalización.
3. **Escalera.** Dos tramos rectos por nivel, descanso sin huecos, pasamanos continuos, contraste en borde de peldaños, iluminación y puertas/desembarcos claros. En V3 esta es una ruta de juego, no una escala normativa de construcción real.
4. **Habitación de paciente.** Zona de cama con monitor y toma clínica, mesa auxiliar móvil, silla/área de visita, almacenamiento, cortina de privacidad, iluminación de cabecera y una ruta clara desde la puerta.
5. **Áreas clínicas.** Laboratorio: mesones, lavamanos, analizador, refrigerador y almacenamiento. Quirófano: mesa, luz, anestesia, carro y lavamanos. Morgue: cámaras, mesa de autopsia, carro y luz de tarea. Estos elementos se usarán como geometría modular optimizada.
6. **Rendimiento.** Reutilizar materiales y prefabs/modulares, luces locales sin sombras donde no aporten lectura, una luz direccional económica, geometría estática agrupada y posterior perfilado en la Iris Xe.

## Fuentes consultadas

- [International Health Facility Guidelines — Main entrance unit](https://www.healthfacilityguidelines.com/ViewPDF/ViewIndexPDF/iHFG_part_b_main_entrance_unit): recepción visible, áreas de espera, CCTV/seguridad y conexión a circulación.
- [NHS Health Building Note 00-04 — Circulation and communication spaces](https://www.england.nhs.uk/wp-content/uploads/2021/05/Health_Building_Note_00-04_-_Circulation_and_communication_spaces_-_updated_April_2013.pdf): escalera con ancho/descansos, iluminación y lectura de huellas/contrahuellas.
- [Joint Commission — Means of egress](https://www.jointcommission.org/en-us/knowledge-library/environment-of-care/means-of-egress): pasillos despejados y ancho para circulación de camas.
- [NSW Design Guide for Health](https://www.planning.nsw.gov.au/sites/default/files/2023-10/design-guide-for-health.pdf): flujo eficiente, orientación y confort de familiares/visitantes.
- [CDC/NIOSH — Evidence-based patient-room design guidelines](https://stacks.cdc.gov/view/cdc/207165): criterios para áreas clínica, baño, visitante y almacenamiento de una habitación.
- [Unity — CharacterController](https://docs.unity3d.com/ja/current/ScriptReference/CharacterController.html) y [CharacterController.Move](https://docs.unity3d.com/jp/current/ScriptReference/CharacterController.Move.html): la ruta se validará contra una cápsula y sus colisiones.
- [Unity 6 — rendimiento URP](https://docs.unity3d.com/cn/6000.0/Manual/urp/optimize-for-better-performance.html): reducir sombras/límites de luces y perfilar configuraciones de URP.
- [Unity ProBuilder API](https://docs.unity3d.com/ja/Packages/com.unity.probuilder%405.0/api/UnityEngine.ProBuilder.html): opción futura para geometría editada manualmente; no se instalará ni se usará sin autorización.

## Pruebas previstas para V3

- Prueba editorial de cada desembarco: superficie de llegada, apertura de puerta, altura libre y borde protegido.
- Prueba de física por segmentos de la ruta: raycasts de suelo, cápsula/`CheckCapsule` contra obstáculos y continuidad de altura entre peldaños/descansos.
- Recorrido manual obligatorio en Play Mode: sótano → planta baja → pisos 1/2/3 y regreso, interacción con puertas, entradas a 203, recepción, seguridad, laboratorio, quirófano y morgue.
- Perfilado manual en la Iris Xe: Game View, Stats, Profiler y Rendering Debugger antes de afirmar un objetivo de FPS.

## Implementación y comprobación V3

Se creó el generador independiente `HospitalV3Generator.cs`, el validador editorial `HospitalV3RouteValidator.cs` y la escena generada `Hospital_Prototype_3D_V3.unity`. V1 y V2 no se modificaron.

- El nuevo núcleo emplea **rampas de colisión continuas** con inclinación aproximada de 18°, por debajo del `slopeLimit` de 55° de Mateo; los peldaños se mantienen como geometría visual sin collider. Esto elimina los microhuecos entre cubos.
- Todos los pisos accesibles comparten el mismo vacío estructural de escalera. Cada transición incluye tramo inferior, descanso medio, tramo superior y desembarco alineado con la losa siguiente.
- El terreno exterior decorativo dejó de tener collider, porque su volumen penetraba el sótano y producía falsos bloqueos; las zonas exteriores transitables conservan sus superficies de carretera, acera, estacionamiento y accesos.
- Se incorporaron marcos de puertas, zócalos/protectores de pared, paneles de techo, luminarias, señalización, recepción con estación de trabajo, cola, directorio y espera; camas, cortinas, monitores y mobiliario de habitación; enfermería, laboratorio, quirófanos, emergencia, morgue, seguridad, administración, instalaciones y fachada.

### Resultado automático (2026-11-01)

Unity compiló correctamente el generador y el validador. Tras regenerar V3, la consola informó:

`[TOB V3] Validacion de Hospital_Prototype_3D_V3: 44 puntos, 0 sin suelo, 0 bloqueados.`

Esta prueba comprueba superficie bajo la ruta y una cápsula de radio 0,30 m y altura 1,76 m, equivalente a la geometría útil del `CharacterController` de Mateo. No sustituye una prueba de control humano: queda pendiente abrir la escena, pulsar Play y recorrer la secuencia completa en ambos sentidos.

### Corrección posterior al recorrido manual informado

El recorrido manual detectó que la transición V3 entre rampas exigía un salto. Se reemplazaron ambas rampas de cada conexión por dos tramos de 12 peldaños físicos: contrahuella de **0,1875 m**, inferior al `stepOffset` de Mateo (0,30 m), y huella de aproximadamente 0,583 m. Los peldaños consecutivos se solapan levemente; los descansos de 3 m se solapan con el último/primer peldaño y el desembarco superior con el último peldaño. No hay una superficie partida que requiera salto.

El diseño responde a la recomendación de descansos completos y libres en la parte superior/inferior de cada tramo del [HBN 00-04](https://www.england.nhs.uk/london/wp-content/uploads/2021/05/Health_Building_Note_00-04_-_Circulation_and_communication_spaces_-_updated_April_2013.pdf) y al comportamiento documentado de [`CharacterController.stepOffset`](https://docs.unity3d.com/ja/6000.0/ScriptReference/CharacterController-stepOffset.html). El ala derecha recibió un muro de núcleo que cierra las habitaciones; sólo la bahía posterior de escalera queda abierta como vestíbulo continuo. La puerta de planta baja se llama ahora `Puerta acceso sotano y escaleras`.

Tras regenerar la escena con este cambio: `44 puntos, 0 sin suelo, 0 bloqueados`.

## Activos profesionales recomendados, no descargados

Antes de arte final conviene sustituir las primitivas de cama, sillas, lámparas quirúrgicas, equipos de anestesia, carros, señalética y herrajes de puertas por modelos 3D con licencia verificada y LODs. No se ha descargado ni instalado ningún paquete.
