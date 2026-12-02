# Vecindario VR: físicas e interacciones

Adaptación de la *Guía técnica: Físicas e interacciones VR en Unity* al proyecto del vecindario
(Unity 6000.3 + XR Interaction Toolkit 3.3.1).

## Cómo montarlo
1. Abre la escena `Assets/Scenes/Vecindario.unity`.
2. Menú **Vecindario VR > 1. Importar Starter Assets y Simulador XR** (solo la primera vez).
3. Espera a que Unity compile y usa **Vecindario VR > 2. Crear mecánicas VR en la escena abierta**.
4. Guarda la escena (Ctrl+S) y presiona **Play**.

Para volver al juego de escritorio: **Vecindario VR > Usar jugador de escritorio (ajolote)**.
Para regresar a VR: **Vecindario VR > Usar jugador VR (XR Origin)**.

## Equivalencias con la guía
| Guía | Vecindario | Configuración |
|---|---|---|
| 2.1 `baby_rake` | **Lata** (`Grab Actividad 2 1`) | Box Collider, Rigidbody (gravedad, no cinemático), XR Grab Interactable *Kinematic*, Throw On Detach **desactivado** |
| 2.2 `dice_blue` | **Pelota** (`Throw Actividad 2 2`) | Sphere Collider con material de rebote, Rigidbody *Continuous Dynamic*, XR Grab Interactable *Velocity Tracking*, Throw On Detach activado, Throw Velocity Scale = 1 |
| 2.3 `crown` → `piggy_bank` | **Bolsa de basura** → **Bote de basura** (`Joint Actividad 2 3`) | `Bolsa_Socket_Point` con Sphere Collider *Is Trigger* (r = 0.35) y XR Socket Interactor; la bolsa tiene XR Grab Interactable. Ambos usan la capa de interacción *Default* |
| 2.4 Pulsador + `Alarm` | **Botón rojo** (`PushButton Actividad 2 4`) | Audio Source en la raíz con la alarma del camión y *Play On Awake* desactivado; `EmergencyStop` con XR Simple Interactable: **Select Entered → AudioSource.Play()**, y XR Poke Filter para presionarlo con el dedo |
| 3 Teletransporte | **Teleport Entrada** → **Teleport Destino** (`Teleport Actividad 3`) | La entrada tiene un Box Collider *Is Trigger*, un Teleportation Anchor y `VRPlatformTeleporter.cs`, con Destination Point = `Target_SpawnPoint`. El XR Origin lleva el Tag **Player** |

La Lata, la Pelota y la Bolsa tienen `ReaparecerSiCae.cs`: si caen bajo el terreno o se alejan más de 60 m, regresan a su lugar.

## Controles del XR Interaction Simulator (sin visor)
- **WASD**: mover lo que estés manipulando · **Q / E**: bajar / subir · **clic derecho**: activar o desactivar la vista con el ratón · **flechas**: girar
- **Tab**: cambiar entre la cabeza, el control izquierdo y el derecho (también **[** / **]** / **H**)
- **G**: agarrar (grip) · **T**: gatillo (trigger) · **I J K L**: palanca (joystick) del control
- **R**: reiniciar la posición de los dispositivos
- Teletransporte: con el control derecho, empuja la palanca hacia adelante (**I**), apunta a una plataforma y suelta. También puedes caminar hasta la plataforma verde.

En modo VR se desactivan los atajos **E** (Mapita), **Q** (menú) y **R** (volver), porque el simulador usa esas teclas.

## Con un visor real
En **Edit > Project Settings > XR Plug-in Management**, activa **OpenXR** en la pestaña de PC y agrega el perfil de interacción de tu visor (por ejemplo, *Oculus Touch Controller Profile*). Después desactiva el objeto *XR Interaction Simulator* de la escena.

---

# Recorrido ecológico con Axo

## Cómo montarlo
1. Con la zona de prácticas ya creada, usa **Vecindario VR > 3. Crear recorrido ecológico (estaciones)**.
2. Guarda la escena y presiona **Play**. Axo te saluda en la Bienvenida (estación 0).

## Cómo funciona
- **Estaciones:** 0 = Bienvenida (lata y pelota) y 1-8, colocadas junto a las casas del vecindario, en lugares planos y despejados. Puedes mover cualquier estación (el objeto raíz `Estacion N - ...`). Las flechas siguen los puntos de `Recorrido Ecologico > Caminos`, calculados con A* para rodear casas, montañas y árboles. Si mueves una estación, vuelve a ejecutar el menú 3 o ajusta esos puntos.
- **Guía:** flechas verdes en el suelo, un faro amarillo sobre la estación activa y una brújula con la distancia en la vista.
- **Axo:** explica cada estación al llegar, da pistas si llevas unos 20 s sin avanzar y dice consejos mientras caminas. Los subtítulos aparecen siempre.
- **Escala:** el vecindario está construido ~5 veces más grande que la escala humana. El jugador VR (componente `EscalaJugadorVR`) y todo lo creado por estos menús se escalan ×5 (`VecindarioVRSetup.Escala`), junto con la gravedad, el alcance de los rayos y el arco del teletransporte.
- **Actividades:** 1 botes de colores (residuo equivocado = regresa a la mesa y Axo explica) · 2 compostera que se llena · 3 arbolito al hoyo (socket) + regadera inclinada · 4 tres interruptores apagan faroles · 5 perilla de la llave + tambo bajo el canalón (socket) · 6 recoger basura y desechos del perro con bono de tiempo · 7 tres bolsas al camión (toca la bocina y se va) · 8 plataforma del eco-bus regresa al inicio → certificado.
- En el editor, **F2** completa la estación actual (para probar rápido).

## Editar lo que dice Axo y los letreros
1. Edita `Assets/VecindarioVR/Resources/Axo/guion.json`: título, letrero, llamado, intro, pistas y éxito de cada estación, más los consejos.
2. Usa **Vecindario VR > Generar voces de Axo**, o ejecuta `Herramientas\GenerarVocesAxo.ps1`. Solo se regeneran las frases que cambiaron, con la voz *Microsoft Sabina* (español de México).
3. Los letreros toman el texto del guion al darle Play; no hay que reconstruir nada.
