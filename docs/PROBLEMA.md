# League of Knowledge — El problema

## Qué pasa hoy
Gran parte de los jugadores de ranked de League of Legends consulta sitios como OP.GG, U.GG o Mobalytics para entender por qué suben o bajan de rango. Esas herramientas muestran mucha información, pero casi toda **agregada sobre la cuenta completa**: KDA, participación en kills, visión, oro, "índices de rendimiento" en forma de radar.

Ese agregado funciona si jugás un solo rol con dos o tres campeones. Pero una gran parte de los jugadores no juega así:

- En **Flex** los roles se reparten según quién está en el grupo: un día jugás jungla, otro soporte.
- En **Solo/Duo** te asignan rol secundario o *autofill*.
- Muchos jugadores **saben jugar más de un rol** y lo aprovechan.

Para ellos, las estadísticas se mezclan. Un jugador con 140 partidas de jungla y 200 repartidas entre mid, ADC y soporte ve un "poca participación en 1v1" o "muchas muertes" que no corresponde a ningún rol concreto. **El número existe, pero no significa nada.** Y para interpretarlo hace falta justamente la experiencia que el jugador todavía no tiene.

## A quién afecta
- Al jugador de nivel bajo y medio (Hierro a Diamante), que es la gran mayoría de la base de jugadores y el que más necesita entender qué mejorar.
- Especialmente al jugador **multirol o de pool variado**, que es penalizado por herramientas que asumen un perfil único.
- Indirectamente, a los equipos de Flex y a los coaches amateurs, que tienen que hacer este análisis a mano.

## Por qué las soluciones actuales no alcanzan
| Herramienta | Qué hace bien | Qué no resuelve |
|---|---|---|
| OP.GG / U.GG | Historial, builds, tier lists | Datos crudos, sin interpretación por contexto |
| Mobalytics (GPI) | Índice de rendimiento y comparación por liga | Mezcla roles en un único perfil; compara contra el promedio de una liga, no contra tu rival directo |
| Coaches con IA | Explicaciones en lenguaje natural | Opinan sobre la cuenta como un todo; la IA genera conclusiones que no siempre se pueden verificar con números |

Ninguna separa la cuenta por lo que el jugador realmente juega ni respeta una estrategia multirol que le está funcionando. La recomendación típica, "jugá un solo rol", puede ser exactamente la equivocada para alguien que sube jugando tres.

## Qué pasa si nadie lo resuelve
El jugador sigue mirando números que no sabe interpretar, toma decisiones equivocadas (abandona un rol que le funciona, insiste con un campeón que no) o directamente deja de intentar mejorar. Se pierde el valor de los datos que el juego ya genera en cada partida.

## Nuestra respuesta
**League of Knowledge** analiza el historial completo de una cuenta **por contexto**: separa rol, clase de campeón, rol principal vs. secundario y período; mide cada contexto contra **tu rival de línea** (mismo rol, misma partida, mismo elo); detecta **qué separa tus victorias de tus derrotas**; y devuelve conclusiones en lenguaje claro, con el número y la cantidad de partidas que las sostienen. Además permite **hacerle preguntas** a la cuenta en lenguaje natural, con una IA que solo puede usar los números que calcula el sistema.

No es 10 % mejor que un radar de estadísticas: es otra pregunta. No "¿cuánto KP tenés?", sino **"¿qué estás haciendo bien y qué te falta en cada cosa que jugás?"**.
