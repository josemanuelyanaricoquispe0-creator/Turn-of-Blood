# TURN OF BLOOD — Dosier de monstruos (referencia Outlast 1 + Whistleblower)

Fecha: 12/11/2026. Investigación hecha por Codex (solo lectura) y revisada por Claude. Es **referencia de principios**, no una lista de personajes a copiar: las criaturas del juego deben ser originales.

**Fiabilidad:** las fichas de enemigos salen de wikis de la comunidad (no de Red Barrels). Codex hizo una sola ronda de búsqueda y Claude no ha abierto cada enlace uno por uno. Velocidades y sentidos concretos de cada enemigo **no están verificados**. Lo marcado **(I)** es inferencia de diseño, no dato del juego.

## 1. Cómo funciona el miedo en Outlast (respaldado por entrevistas de Red Barrels)
- Nació de la visión nocturna y del metraje encontrado; se quitaron las armas a propósito: el jugador solo huye y se esconde (armarios, camas). La pila de la cámara se gasta y obliga a buscar baterías.
  Fuentes: [Game Informer](https://gameinformer.com/games/outlast/b/pc/archive/2013/04/25/discussing-mainstream-horror-and-influences-with-red-barrels.aspx), [ensayo del cofundador](https://gamedeveloper.com/design/horror-in-the-making-how-red-barrels-outlasted-i-outlast-i-).

## 2. Enemigos de referencia (resumen, con palabras propias)
| Enemigo | Silueta / rasgo que lo identifica | Cómo asusta (juego) | Sonido |
|---|---|---|---|
| Chris Walker | Enorme, torso descubierto, cadenas, rostro mutilado | Persigue rápido, rompe puertas, revisa camas y armarios | Respiración pesada, cadenas |
| Father Martin | Túnica negra con cruz blanca | No caza: manipula, seda y dirige al jugador | Voz serena, himnos |
| Dr. Trager | Delgadísimo, lentes, mascarilla rota, tijeras grandes | Falsa ayuda por intercomunicador, luego captura | Voz amable que pasa a gritos |
| Eddie Gluskin (DLC) | Alto, camisa clara, chaleco y pajarita oscuros | Persecución guionizada; esconderse no siempre salva | Canta melodías románticas |
| Walrider | Contorno humano negro, más visible con visión nocturna | Atraviesa puertas; los escondites no valen | Presencia ambiental difícil de localizar |
| Pacientes (Variants) | Desde frágiles hasta enormes | Algunos cazan, otros no; sorpresas (el de silla de ruedas) | Gritos, conversaciones |
| Frank Manera (DLC) | Barba, cicatrices en el torso, sierra circular | Persigue con ruido mecánico | La sierra avisa |
| Gemelos | Pareja desnuda con armas | Cierran rutas, caminan, casi no hablan | Charla calmada |
| Dennis (DLC) | Calvo, uniforme gris verdoso, esposas | Persigue hacia Gluskin | Varias voces tras un tabique |

Nota: «Jim Gumb» **no es un enemigo de Outlast**. Fue un error mío al preparar la tarea (Jame Gumb es de *El silencio de los corderos*). Codex lo detectó.

## 3. Principios aprovechables (I)
- Identidad = **silueta + movimiento + sonido**, antes que detalle facial.
- Alternar amenaza evidente, silencio y falsa ayuda.
- Anunciar con consecuencias (puertas rotas, ruidos, víctimas).
- La cámara de Mateo revela información útil y a la vez distrae.
- Amenazas basadas en anomalías y conductas; no equiparar enfermedad mental con monstruosidad.

## 4. Qué NO imitar
Nombres y ficción Murkoff/Walrider; gigante encadenado con rostro mutilado; falso cirujano flaco con tijeras y lentes; novio mutilador con chaleco azul; gemelos desnudos con armas; enjambre humanoide de nanomáquinas; diálogos, música, modelos y escenas equivalentes.

## 5. Seis criaturas originales propuestas por Codex (I)
Presupuestos: triángulos LOD0 por criatura para Iris Xe / 12 GB; **orientativos, hay que probarlos en Unity**.
| Nombre provisional | Aspecto | Conducta y sonido | Cómo se esquiva | Triángulos; animación |
|---|---|---|---|---|
| El Pliegue | Cuerpo plano doblado en tres, piel gris cerosa | Avanza por juntas; crujido de cartón húmedo | Cruzar salas sin grietas continuas | 8–12 mil; rig flexible |
| La Campana | Torso colgante dentro de cápsula cerámica, sin rostro | Detecta vibraciones del suelo; resonancia grave | Caminar sobre alfombras y parar en sus pulsos | 10–14 mil; balanceo y ataque |
| El Coro Seco | Organismo radial de seis lóbulos | Repite sonidos recientes para atraer | Notar repeticiones idénticas y cambiar de ruta | 12–18 mil; rig radial |
| La Costra | Masa baja y ancha, placas blancas y grietas | Ocupa pasos tras oír puertas; raspado mineral | Abrir un señuelo y rodear | 6–10 mil; rig corto |
| El Intermitente | Tres patas largas, saco opaco suspendido | Se mueve durante apagones; golpe eléctrico previo | Mantener luz estable y cruzar en las pausas | 10–16 mil; rig trípode |
| La Marea Quieta | Colonia de almohadillas translúcidas en el techo | Desciende ante respiración cercana; burbujeo | Mantener distancia, pasar bajo techos altos | 4–8 mil; deformación |

## 6. Reglas para prompts de generación 3D
1. Anatomía y materiales concretos (proporciones, piel, ropa, desgaste), sin nombrar personajes existentes.
2. Cuerpo completo, pose neutral, extremidades separadas, luz uniforme, fondo simple (necesario para autorig; [Adobe Mixamo](https://helpx.adobe.com/sg/creative-cloud/faq/mixamo-faq.html)).
3. Objetivos verificables: triángulos, UV sin solapes, normales correctas. Ningún prompt garantiza buena topología: se revisa y corrige antes de animar.

## 7. Nuestros dos modelos actuales (revisados el 12/11/2026, solo lectura)
Origen por confirmar: `C:\Users\josem\Downloads\mousntro1.blend` y `mousntro2.blend`.
- Una sola malla cada uno: **467.123** y **931.376** triángulos; texturas de 2048×2048 incluidas; sin esqueleto, sin animación; ~1,9 m (escala correcta).
- No sirven tal cual: hay que rehacer la malla (~15–30 mil triángulos), pasar el detalle a un mapa de normales, hacer rig y probar en Unity.
- mousntro1: pálido y esquelético, legible a simple vista. mousntro2: negro con espinas, riesgo de perderse en la oscuridad (ajustar material o contraluz).

## 8. Decisiones pendientes (nada se genera ni se gasta sin autorización)
- ¿De dónde vienen los dos modelos (licencia, créditos gastados)?
- ¿Se optimiza mousntro1 como prueba con Codex?
- ¿Cuáles de las 6 criaturas pasan a ficha con coste de créditos antes de generar?
