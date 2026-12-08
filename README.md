# Vecindario Ecológico VR

Simulador de realidad virtual hecho en **Unity 6 (6000.3.11f1, URP)** para la materia de Simuladores Virtuales.
El jugador recorre un vecindario y completa **8 estaciones** con actividades de cuidado del medio ambiente,
guiado por **Axo**, un ajolote que narra con voz sintética y subtítulos.

---

## Cómo abrir y probar el proyecto

1. Clona el repositorio. Necesitas **Git LFS** (`git lfs install`) para descargar modelos, texturas y audios.
2. Abre la carpeta con **Unity 6000.3.11f1** desde Unity Hub.
3. Unity abre una escena vacía ("Untitled"). Abre **`Assets/Scenes/Vecindario.unity`**.
4. Presiona **Play**. No hace falta ejecutar ningún menú, porque todo ya está guardado en la escena.

### Controles sin visor (XR Interaction Simulator)

| Tecla | Acción |
|---|---|
| **W A S D** | Caminar |
| **Clic derecho** | Activar o desactivar la vista con el ratón |
| **Flechas** | Girar |
| **Q / E** | Bajar / subir |
| **Tab** (o **[** / **]** / **H**) | Cambiar entre cabeza, control izquierdo y control derecho |
| **G** | Agarrar (grip) |
| **T** | Gatillo (trigger) |
| **I J K L** | Palanca (joystick) del control seleccionado |
| **R** | Reiniciar la posición de los controles |
| **F2** | *(solo en el editor)* Completar la estación actual, para probar rápido |


### Con un visor real
1. En **Edit > Project Settings > XR Plug-in Management**, activa **OpenXR** en la pestaña de PC.
2. En **OpenXR**, agrega el perfil de interacción de tu visor (por ejemplo, *Oculus Touch Controller Profile*).
3. Desactiva el objeto **XR Interaction Simulator** de la escena.

### Volver al juego de escritorio (ajolote)
Usa el menú **Vecindario VR > Usar jugador de escritorio (ajolote)**. Para regresar a VR: **Vecindario VR > Usar jugador VR (XR Origin)**.

---

## Cómo funciona el recorrido

1. **Bienvenida (estación 0).** Apareces frente a una mesa. Axo te enseña lo básico: agarrar y soltar la lata, y lanzar la pelota.
2. **Salida al vecindario.** Al terminar la práctica, las flechas verdes del suelo te llevan caminando a la estación 1.
3. **Estaciones 1 a 8.** Están repartidas junto a las casas del vecindario. En cada una:
   - Axo te llama, y **flechas verdes en el suelo** te llevan rodeando las casas.
   - Un **faro amarillo** marca la estación activa, y una **brújula** en tu vista indica la distancia.
   - Al llegar, Axo explica la actividad y un **letrero** la resume.
   - Si llevas un rato sin avanzar, Axo te da una **pista**.
   - Un **contador** en pantalla muestra el progreso (por ejemplo, "Residuos separados: 2 de 6").
   - Al completarla ganas **puntos** y se activa la siguiente.
4. **Eco-bus (estación 8).** Un autobús eléctrico (energía solar y eólica) espera en la parada. Al pararte en la plataforma junto a la puerta, **subes al autobús**, que te lleva de regreso a la bienvenida mientras Axo explica los beneficios del transporte público con energía renovable. Al bajar aparece el **certificado de Ciudadano Ecológico** con tu puntuación.

Mientras caminas entre estaciones, Axo comparte **consejos ecológicos**. Al pasar cerca de una casa con **paneles solares**, Axo explica los beneficios de la energía renovable (una vez por partida, sin interrumpir actividades).

### Las actividades

| # | Estación | Qué hay que hacer | Mecánica VR |
|---|---|---|---|
| 0 | Bienvenida | Agarrar y soltar la lata; lanzar la pelota | Agarre y lanzamiento |
| 1 | Separación de residuos | Poner 6 residuos en el bote correcto: verde orgánicos, azul papel/cartón, amarillo plásticos/latas, rojo vidrio. Si te equivocas, el residuo regresa a la mesa y Axo explica | Agarre + zonas receptoras |
| 2 | Composta | Echar los restos de fruta a la compostera, que se va llenando. La botella de plástico no va ahí | Agarre + zona receptora |
| 3 | Plantar un árbol | Colocar el arbolito en el hoyo y regarlo inclinando la regadera hasta que crezca | Socket + inclinación |
| 4 | Ahorro de energía | Presionar 3 interruptores para apagar los faroles encendidos de día | Botones (poke) |
| 5 | Cuidado del agua | Cerrar la llave que gotea y poner el tambo azul bajo el canalón para juntar lluvia | Botón + socket |
| 6 | Limpieza del parque | Recoger 5 basuras y 2 desechos del perrito. Si terminas en menos de 2 minutos ganas puntos extra | Agarre + temporizador |
| 7 | Entrega al camión | Subir 3 bolsas al camión; al terminar toca la bocina y se va | Agarre + zona receptora |
| 8 | Viaje en el eco-bus | Subir al autobús y viajar de regreso al inicio | Plataforma + animación de viaje |

---

## Modificaciones realizadas

### 1. Paquetes de realidad virtual
- Se agregaron a `Packages/manifest.json`:
  - **XR Interaction Toolkit 3.3.1**
  - **XR Plug-in Management 4.5.4**
  - **OpenXR 1.16.1**
- Se importaron los samples **Starter Assets** (XR Origin, controles, teletransporte) y **XR Interaction Simulator** (`Assets/Samples/`).
- Se corrigieron las reglas de *Project Validation*:
  - la capa de interacción 31 ahora se llama "Teleport";
  - se activó *Run In Background*.

### 2. Mecánicas de la guía técnica (zona de prácticas)
Basadas en la *Guía técnica: Físicas e interacciones VR en Unity*:

| Guía | En el vecindario |
|---|---|
| 2.1 Agarre y liberación | **Lata**: XR Grab Interactable *Kinematic*, sin heredar velocidad al soltar |
| 2.2 Lanzamiento | **Pelota**: *Velocity Tracking*, material de rebote, *Throw On Detach* |
| 2.3 Socket | **Bolsa de basura** → **Bote** con XR Socket Interactor |
| 2.4 Botón con alarma | **Botón rojo**: XR Simple Interactable + Poke Filter → reproduce la alarma |

### 3. Escala del mundo
El vecindario está construido unas **5 veces más grande que la escala humana**: casas, personas, perros y camión.
En lugar de encoger todo el mundo:
- el **XR Origin** se escala ×5 con el componente `EscalaJugadorVR`, que además ajusta:
  - la gravedad (×5);
  - el alcance de los rayos;
  - el arco del teletransporte;
  - la velocidad al caminar (multiplicador ×3, configurable en el Inspector);
- todo lo creado para el recorrido (mesas, botes, letreros, actividades) se construye en metros humanos dentro de objetos escalados ×5.

### 4. Sistema del recorrido y Axo
- **Narrador (`NarradorAxo`):** cola de frases con audio y subtítulos.
- **Voces sintéticas:**
  - generadas con la voz de Windows *Microsoft Sabina* (español de México) por `Herramientas/GenerarVocesAxo.ps1`;
  - se guardan como `.wav` en `Assets/VecindarioVR/Resources/Axo/Voces/`.
- **Guion (`guion.json`):** todos los textos de Axo y de los letreros en un solo archivo.
- **HUD (`HUDAxo`):** subtítulos, progreso y puntos, contador de la actividad, brújula y certificado final. Sigue la vista del jugador.
- **Guía (`GuiaCamino`):** flechas animadas en el suelo y faro sobre la estación activa.
- **Gestor (`GestorRecorrido`):** activa las estaciones en orden, suma puntos y da consejos.
- **Estaciones (`Estacion`):** detectan la llegada del jugador, dan pistas y avisan al completarse.

### 5. Herramientas de editor (menú **Vecindario VR**)
Las mecánicas, las estaciones y los caminos se generan automáticamente con estos menús:

| Menú | Qué hace |
|---|---|
| **1. Importar Starter Assets y Simulador XR** | Importa los samples de XR Interaction Toolkit |
| **2. Crear mecánicas VR en la escena abierta** | Crea la zona de prácticas cerca del inicio del ajolote, en terreno plano, y el XR Origin escalado |
| **3. Crear recorrido ecológico (estaciones)** | Crea las 9 estaciones con sus actividades y letreros, y traza los caminos |
| **4. Cambiar a eco-bus** | Con el prefab del autobús seleccionado en Project: cambia el camión que recorre el mapa por el eco-bus y rehace la estación 8 (parada, viaje y ruta) |
| **Girar modelo del eco-bus 180°** | Por si el modelo del autobús quedó avanzando en reversa |
| **Agregar interior al eco-bus** | Rehace el interior del autobús (piso, asientos, ventanales, luz) sin tocar la ruta |
| **5. Poner el inicio en la casa seleccionada** | Con la casa del equipo seleccionada en Hierarchy: el jugador empieza dentro de ella y las flechas lo llevan desde su salida a la Bienvenida |
| **Generar voces de Axo** | Regenera los audios que cambiaron en el guion |
| **6. Poner paneles solares en casas** | Coloca el panel solar (`Assets/solar-panel`) sobre el techo de algunas casas, siguiendo su inclinación. Usa las casas seleccionadas en Hierarchy o, si no hay, una sí y una no (House1, House3…). Volver a usarlo reemplaza los paneles |
| **7. NPCs caminando por el vecindario** | Con personajes de Mixamo (FBX *With Skin*, animación *Walking* con *In Place*): los configura como Humanoid, les pone sus texturas y los hace caminar en circuito por la orilla de las calles. Usa los FBX seleccionados en Project o todos los `*_Walking.fbx`. Volver a usarlo reemplaza a los NPCs |
| **8. Ajustar tamaño de casas y objetos** | Mide casas y objetos del pueblo en metros "humanos" (el jugador está a escala ×5) y los ajusta a una altura realista (casas de 5 a 8 m, postes 5 m, botes 1 m…). Muestra la lista antes de aplicar y vuelve a acomodar los paneles solares |
| **Corregir zona de prácticas y estación 1** | Aplica a la escena ya armada: etiquetas de la práctica sin números y sin encimarse, quita el teletransporte (recalcula las flechas a la estación 1) y gira los botes de colores para que su texto mire al jugador |
| **Revisar validación XR** | Lista y corrige las reglas de Project Validation |
| **Usar jugador VR / de escritorio** | Cambia entre el XR Origin y el ajolote |

Al crear el recorrido:
- Las estaciones se colocan **junto a las casas**, en lugares planos y despejados, a la altura del pueblo.
- Se evitan las **montañas**: son modelos sin colisión, así que se les agregan colisiones temporales solo mientras se calcula y no se guardan.
- Las flechas siguen un **camino calculado con A\*** que rodea casas, montañas y árboles (objetos `Caminos` dentro de `Recorrido Ecologico`).
- El camión de la estación 7 busca una posición donde no choque con nada.
- El eco-bus de la estación 8 se estaciona en un lugar libre junto a la parada, y su ruta de regreso se calcula con A\* **solo sobre la carretera** (superficies de EasyRoads3D), por el carril derecho y sin vueltas en U (objeto `Ruta eco-bus`). La parada y la estación 8 se colocan en la orilla de la carretera más cercana. El camión de basura que daba vueltas queda **desactivado** (no borrado) y lo sustituye `Eco-bus (ruta)`.

> Volver a ejecutar los menús 2 o 3 **reemplaza** lo que haya; se pierden los ajustes hechos a mano en esas partes.

### 6. Otros ajustes
- En modo VR se desactivan los atajos **E** (mapa), **Q** (menú) y **R** (volver), porque el simulador usa esas teclas.
- Los objetos agarrables tienen `ReaparecerSiCae`: si caen bajo el terreno o se alejan mucho, regresan a su lugar.

---

## Estructura de archivos nuevos

```
Assets/VecindarioVR/
├── Editor/                         Herramientas del menú "Vecindario VR"
│   ├── VecindarioVRSetup.cs        Paso 1 y 2, utilidades y escala
│   ├── VecindarioRecorridoSetup.cs Paso 3: estaciones, actividades y ubicación
│   ├── CaminosRecorrido.cs         Búsqueda de caminos (A*) para las flechas
│   ├── VecindarioEcoBusInterior.cs Interior del eco-bus (el modelo descargado es sólo la carrocería)
│   ├── VecindarioEcoBusSetup.cs    Paso 4: eco-bus de ruta y estación 8
│   ├── CaminoPorCalles.cs          Rutas por la carretera (A* sobre EasyRoads3D)
│   ├── VecindarioInicioSetup.cs    Paso 5: inicio en la casa del equipo
│   ├── VecindarioPanelesSolares.cs Paso 6: paneles solares en los techos
│   ├── VecindarioNPCs.cs           Paso 7: NPCs caminando por las calles
│   ├── VecindarioEscalas.cs        Paso 8: tamaño realista de casas y objetos
│   └── VecindarioValidacionXR.cs   Revisión de Project Validation
├── Scripts/
│   ├── VRPlatformTeleporter.cs     Teletransporte por plataforma (ya no se usa en la zona de prácticas)
│   ├── NPCCaminante.cs             NPC que recorre un circuito con la animación de caminar
│   ├── ReaparecerSiCae.cs
│   ├── EscalaJugadorVR.cs          Escala ×5 del jugador VR
│   └── Recorrido/                  Axo, HUD, estaciones y actividades
│       ├── GestorRecorrido.cs, Estacion.cs, GuiaCamino.cs, Letrero.cs
│       ├── NarradorAxo.cs, HUDAxo.cs, GuionAxo.cs, UtilRecorrido.cs
│       ├── Residuo.cs, Receptor.cs, ActividadEntrega.cs     (estaciones 1, 2, 6, 7)
│       ├── ActividadArbol.cs, Regadera.cs                   (estación 3)
│       ├── ActividadInterruptores.cs                        (estación 4)
│       ├── ActividadAgua.cs                                 (estación 5)
│       ├── CamionSeVa.cs                                    (estación 7)
│       ├── ViajeEcoBus.cs                                   (estación 8)
│       ├── AvisoPanelesSolares.cs                           (Axo habla de energía renovable junto a los paneles)
│       └── ActividadBienvenida.cs                           (estación 0)
├── Resources/Axo/
│   ├── guion.json                  Textos de Axo y letreros
│   └── Voces/                      Audios generados (.wav)
├── Materiales/                     Materiales creados por las herramientas
└── LEEME.md                        Notas técnicas de la zona de prácticas
Herramientas/GenerarVocesAxo.ps1    Generador de voces (Windows)
```

---

## Cómo modificar

### Cambiar lo que dice Axo o los letreros
1. Edita `Assets/VecindarioVR/Resources/Axo/guion.json`. Cada estación tiene:
   - `titulo` y `letrero`;
   - `llamado` (cuando te llama), `intro` (al llegar), `pistas` y `exito` (al completarla).
   
   También hay `consejos` y frases `generales`.
2. Usa **Vecindario VR > Generar voces de Axo** (o ejecuta `Herramientas\GenerarVocesAxo.ps1`). Solo se regeneran las frases que cambiaron.
3. Los letreros toman el texto al darle Play; no hay que reconstruir nada.

### Mover una estación
Mueve o gira el objeto raíz `Estacion N - ...` dentro de `Recorrido Ecologico`; la actividad se mueve con él.
Si después las flechas atraviesan algo, vuelve a ejecutar el menú 3, o ajusta los puntos de `Caminos > Camino N`.

### Ajustar la velocidad al caminar
Selecciona **XR Origin (XR Rig)** y cambia **Multiplicador Velocidad** en el componente *Escala Jugador VR*.
