using System.Collections.Generic;
using System.IO;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using PMSample = UnityEditor.PackageManager.UI.Sample;

/// <summary>
/// Herramienta de editor que monta en la escena abierta las mecánicas de la
/// "Guía técnica: Físicas e interacciones VR" adaptadas al vecindario:
///   2.1 Agarre (Lata) · 2.2 Lanzamiento (Pelota) · 2.3 Socket (Bolsa → Bote)
///   2.4 Botón con alarma · 3 Teletransporte entre plataformas.
/// Menú: Vecindario VR.
/// </summary>
public static class VecindarioVRSetup
{
    internal const string Menu = "Vecindario VR/";
    internal const string Carpeta = "Assets/VecindarioVR";
    internal const string CarpetaMat = Carpeta + "/Materiales";
    internal const string NombreZona = "Zona Practicas VR";
    internal const string PaqueteXRI = "com.unity.xr.interaction.toolkit";

    /// <summary>
    /// El vecindario está hecho ~5 veces más grande que la escala humana (casas, personas, perros, camión).
    /// Todo lo que crean estas herramientas (y el jugador VR) se escala por este factor para que coincida.
    /// </summary>
    internal const float Escala = 5f;

    internal const string RutaAlarma = "Assets/Audio/ruido a bocina de un camion - ruido a alarma (320k).mp3";
    internal const string RutaHash = "Assets/Hash Game studios/Trash Bag & Trash Box/Resources/Prefabs/";
    internal const string RutaLata = RutaHash + "Garbage/Canned/Soda/Soda can 1 red.prefab";
    internal const string RutaBolsa = RutaHash + "Trash bags/Trash bag 1/Trash bag 1 clean black.prefab";
    internal const string RutaBote = RutaHash + "Trash bin 1/Trash bin 1.prefab";

    internal static readonly string[] NombresSimulador = { "XR Interaction Simulator", "XR Device Simulator" };

    // ------------------------------------------------------------------
    // 1. Importar samples de XR Interaction Toolkit
    // ------------------------------------------------------------------

    [MenuItem(Menu + "1. Importar Starter Assets y Simulador XR", priority = 1)]
    public static void ImportarSamples()
    {
        var importados = new List<string>();
        var pendientes = new List<string>();

        foreach (PMSample s in PMSample.FindByPackage(PaqueteXRI, string.Empty))
        {
            bool loQueremos = s.displayName == "Starter Assets" || s.displayName == "XR Interaction Simulator";
            if (!loQueremos) continue;

            if (s.isImported)
            {
                importados.Add(s.displayName + " (ya estaba)");
                continue;
            }

            if (s.Import(PMSample.ImportOptions.OverridePreviousImports | PMSample.ImportOptions.HideImportWindow))
                importados.Add(s.displayName);
            else
                pendientes.Add(s.displayName);
        }

        AssetDatabase.Refresh();

        if (importados.Count == 0 && pendientes.Count == 0)
        {
            EditorUtility.DisplayDialog("Vecindario VR",
                "No se encontraron los samples de XR Interaction Toolkit.\n\n" +
                "Comprueba en Window > Package Manager que el paquete esté instalado.", "OK");
            return;
        }

        string msg = "Importados:\n• " + string.Join("\n• ", importados);
        if (pendientes.Count > 0) msg += "\n\nNo se pudieron importar:\n• " + string.Join("\n• ", pendientes);
        msg += "\n\nCuando Unity termine de compilar, usa:\nVecindario VR > 2. Crear mecánicas VR en la escena abierta.";
        EditorUtility.DisplayDialog("Vecindario VR", msg, "OK");
    }

    // ------------------------------------------------------------------
    // 2. Crear mecánicas
    // ------------------------------------------------------------------

    [MenuItem(Menu + "2. Crear mecánicas VR en la escena abierta", priority = 2)]
    public static void CrearMecanicas()
    {
        GameObject prefabOrigin = BuscarPrefab("XR Origin (XR Rig)");
        if (prefabOrigin == null)
        {
            if (EditorUtility.DisplayDialog("Vecindario VR",
                    "No encuentro el prefab 'XR Origin (XR Rig)'. Primero hay que importar los Starter Assets " +
                    "de XR Interaction Toolkit.\n\n¿Importarlos ahora? Después vuelve a ejecutar este menú.",
                    "Importar", "Cancelar"))
            {
                ImportarSamples();
            }
            return;
        }

        GameObject prefabSimulador = null;
        foreach (string n in NombresSimulador)
        {
            prefabSimulador = BuscarPrefab(n);
            if (prefabSimulador != null) break;
        }

        Scene escena = SceneManager.GetActiveScene();

        GameObject zonaVieja = BuscarPorNombre(NombreZona);
        if (zonaVieja != null)
        {
            if (!EditorUtility.DisplayDialog("Vecindario VR",
                    $"Ya existe '{NombreZona}' en la escena. ¿Reemplazarla por una nueva?", "Reemplazar", "Cancelar"))
                return;
        }

        Undo.SetCurrentGroupName("Crear mecánicas VR");
        int grupoUndo = Undo.GetCurrentGroup();

        if (zonaVieja != null)
        {
            // Las plataformas de destino viven fuera de la zona; se borran también.
            GameObject destinoViejo = BuscarPorNombre("Teleport Destino");
            if (destinoViejo != null) Undo.DestroyObjectImmediate(destinoViejo);
            Undo.DestroyObjectImmediate(zonaVieja);
        }

        Physics.SyncTransforms();

        List<Collider> temporales = CollidersTemporales();

        // --- Referencia: el jugador de escritorio (ajolote) ---
        GameObject ajolote = BuscarPorComponente("JugadorAjolote");
        Vector3 basePos;
        Vector3 adelante;
        if (ajolote != null)
        {
            // El modelo del ajolote está desplazado respecto a su transform: usar el centro de su CharacterController.
            CharacterController ccAjolote = ajolote.GetComponent<CharacterController>();
            basePos = ccAjolote != null ? ajolote.transform.TransformPoint(ccAjolote.center) : ajolote.transform.position;
            adelante = Plano(ajolote.transform.forward);
        }
        else if (SceneView.lastActiveSceneView != null)
        {
            basePos = SceneView.lastActiveSceneView.pivot;
            adelante = Plano(SceneView.lastActiveSceneView.rotation * Vector3.forward);
        }
        else
        {
            basePos = Vector3.zero;
            adelante = Vector3.forward;
        }
        basePos.y = Suelo(basePos);
        float alturaTerrenoBase = AlturaTerreno(basePos);
        if (!float.IsNaN(alturaTerrenoBase)) basePos.y = alturaTerrenoBase;

        // --- Elegir un lugar despejado para la zona de prácticas ---
        var ignorar = new HashSet<Collider>();
        if (ajolote != null) ignorar.UnionWith(ajolote.GetComponentsInChildren<Collider>(true));
        foreach (XROrigin xo in Object.FindObjectsByType<XROrigin>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            ignorar.UnionWith(xo.GetComponentsInChildren<Collider>(true));

        // Un lugar al aire libre cerca del ajolote donde quepa la zona (≈ 10 x 7 m humanos) y el jugador.
        Vector3 dir = adelante;
        Vector3 centroZona = basePos + dir * 8f * Escala;
        bool despejado = false;
        foreach (float dist in new[] { 8f, 11f, 14f, 18f, 23f })
        {
            foreach (float ang in new[] { 0f, 45f, -45f, 90f, -90f, 135f, -135f, 180f })
            {
                Vector3 d = Quaternion.Euler(0f, ang, 0f) * adelante;
                Vector3 c = basePos + d * dist * Escala;
                c.y = Suelo(c);
                Quaternion r = Quaternion.LookRotation(d);
                Vector3 cz = c + r * new Vector3(-1f, 0f, -1f) * Escala;
                Vector3 mz = new Vector3(5f, 1f, 3.5f) * Escala;
                if (TerrenoParejo(cz, mz, r, basePos.y, 0.6f * Escala) && Despejado(cz, mz, r, ignorar))
                {
                    dir = d;
                    centroZona = c;
                    despejado = true;
                    break;
                }
            }
            if (despejado) break;
        }
        centroZona.y = Suelo(centroZona);
        Quaternion rotZona = Quaternion.LookRotation(dir);

        GameObject zona = new GameObject(NombreZona);
        Undo.RegisterCreatedObjectUndo(zona, "Crear zona VR");
        zona.transform.SetPositionAndRotation(centroZona, rotZona);
        zona.transform.localScale = Vector3.one * Escala; // todo lo de adentro se construye en metros humanos
        const float K = Escala;

        // --- Materiales ---
        Material matMesa = Mat("VR_Mesa", new Color(0.55f, 0.36f, 0.2f));
        Material matPedestal = Mat("VR_Pedestal", new Color(0.18f, 0.18f, 0.2f));
        Material matPlaca = Mat("VR_PlacaAmarilla", new Color(0.95f, 0.78f, 0.1f));
        Material matBoton = Mat("VR_BotonRojo", new Color(0.85f, 0.05f, 0.05f), 0.7f, true);
        Material matPelota = Mat("VR_Pelota", new Color(1f, 0.45f, 0.05f), 0.6f);
        Material matEntrada = Mat("VR_TeleportEntrada", new Color(0.1f, 0.85f, 0.35f), 0.5f, true);
        Material matDestino = Mat("VR_TeleportDestino", new Color(0.1f, 0.55f, 1f), 0.5f, true);

        // --- Mesa ---
        const float altoMesa = 0.85f;
        GameObject mesa = Primitiva(PrimitiveType.Cube, "Mesa", zona.transform,
            EnSuelo(zona.transform, new Vector3(0f, altoMesa * 0.5f, 0f)), rotZona,
            new Vector3(2.4f, altoMesa, 0.8f), matMesa);
        float topeMesa = mesa.transform.position.y + altoMesa * 0.5f * K;

        // ==================================================================
        // Actividad 2.1 · Agarre y liberación básica (Lata)
        // ==================================================================
        GameObject g21 = Grupo("Grab Actividad 2 1", zona.transform);
        Vector3 posLata = zona.transform.TransformPoint(new Vector3(-0.8f, 0f, 0f));
        posLata.y = topeMesa;
        GameObject lata = Modelo(RutaLata, "Lata", 0.13f * K, true, PrimitiveType.Cylinder, matPelota, g21.transform,
            posLata, rotZona, out _);
        XRGrabInteractable grabLata = HacerAgarrable(lata, 0.3f, CollisionDetectionMode.Discrete);
        grabLata.movementType = XRBaseInteractable.MovementType.Kinematic;
        grabLata.throwOnDetach = false; // cae por gravedad sin heredar la velocidad de la mano
        Reaparecer(lata);
        Etiqueta(g21.transform, "2.1 Agarre\n(Lata)", posLata + Vector3.up * 0.9f * K, rotZona);

        // ==================================================================
        // Actividad 2.2 · Lanzamiento con trayectoria (Pelota)
        // ==================================================================
        GameObject g22 = Grupo("Throw Actividad 2 2", zona.transform);
        Vector3 posPelota = zona.transform.TransformPoint(new Vector3(-0.1f, 0f, 0f));
        posPelota.y = topeMesa + 0.07f * K;
        GameObject pelota = Primitiva(PrimitiveType.Sphere, "Pelota", g22.transform, posPelota, rotZona,
            Vector3.one * 0.14f, matPelota);
        PhysicsMaterial rebote = MatFisico("VR_Rebote", 0.75f);
        pelota.GetComponent<SphereCollider>().sharedMaterial = rebote;
        XRGrabInteractable grabPelota = HacerAgarrable(pelota, 0.2f, CollisionDetectionMode.ContinuousDynamic);
        grabPelota.movementType = XRBaseInteractable.MovementType.VelocityTracking;
        grabPelota.trackPosition = true;
        grabPelota.trackRotation = true;
        grabPelota.throwOnDetach = true;
        grabPelota.throwVelocityScale = 1.0f;       // súbelo a 1.2 si quieres lanzamientos más fuertes
        grabPelota.throwAngularVelocityScale = 1.0f;
        Reaparecer(pelota);
        Etiqueta(g22.transform, "2.2 Lanzamiento\n(Pelota)", posPelota + Vector3.up * 0.85f * K, rotZona);

        // ==================================================================
        // Actividad 2.3 · Acoplamiento por Socket (Bolsa → Bote de basura)
        // ==================================================================
        GameObject g23 = Grupo("Joint Actividad 2 3", zona.transform);

        Vector3 posBote = EnSuelo(zona.transform, new Vector3(-2.1f, 0f, 0.2f));
        GameObject bote = Modelo(RutaBote, "Bote de basura", 1.0f * K, false, PrimitiveType.Cylinder, matPedestal,
            g23.transform, posBote, rotZona, out _);
        float topeBote = Limites(bote).max.y;

        Vector3 posBolsa = zona.transform.TransformPoint(new Vector3(0.65f, 0f, 0f));
        posBolsa.y = topeMesa;
        GameObject bolsa = Modelo(RutaBolsa, "Bolsa de basura", 0.5f * K, true, PrimitiveType.Sphere, matPedestal,
            g23.transform, posBolsa, rotZona, out Vector3 pivoteBolsa);
        XRGrabInteractable grabBolsa = HacerAgarrable(bolsa, 1.0f, CollisionDetectionMode.Discrete);
        grabBolsa.movementType = XRBaseInteractable.MovementType.Instantaneous;
        grabBolsa.throwOnDetach = true;
        Reaparecer(bolsa);

        // Punto de acoplamiento sobre la boca del bote.
        GameObject socketPunto = new GameObject("Bolsa_Socket_Point");
        socketPunto.transform.SetParent(g23.transform, false);
        socketPunto.transform.SetPositionAndRotation(
            new Vector3(posBote.x, topeBote + 0.02f * K, posBote.z) + pivoteBolsa, rotZona);
        SphereCollider zonaSocket = socketPunto.AddComponent<SphereCollider>();
        zonaSocket.isTrigger = true;
        zonaSocket.radius = 0.35f;
        XRSocketInteractor socket = socketPunto.AddComponent<XRSocketInteractor>();
        socket.attachTransform = socketPunto.transform;
        socket.showInteractableHoverMeshes = true;
        Etiqueta(g23.transform, "2.3 Socket\nBolsa → Bote", new Vector3(posBote.x, topeBote + 0.9f * K, posBote.z), rotZona);

        // ==================================================================
        // Actividad 2.4 · Pulsador con alarma
        // ==================================================================
        Vector3 posBoton = EnSuelo(zona.transform, new Vector3(2.0f, 0f, 0f));
        GameObject g24 = new GameObject("PushButton Actividad 2 4");
        g24.transform.SetParent(zona.transform, false);
        g24.transform.SetPositionAndRotation(posBoton, rotZona);

        AudioSource audio = g24.AddComponent<AudioSource>();
        audio.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(RutaAlarma);
        audio.playOnAwake = false; // que no suene al iniciar la escena
        audio.loop = false;
        audio.spatialBlend = 1f;
        audio.minDistance = 2f;
        audio.maxDistance = 40f;
        if (audio.clip == null) Debug.LogWarning("[Vecindario VR] No se encontró el clip de alarma en " + RutaAlarma);

        const float altoPedestal = 1.0f;
        Primitiva(PrimitiveType.Cube, "Pedestal", g24.transform,
            posBoton + Vector3.up * (altoPedestal * 0.5f * K), rotZona, new Vector3(0.35f, altoPedestal, 0.35f), matPedestal);

        GameObject visuals = Grupo("Visuals", g24.transform);
        Primitiva(PrimitiveType.Cube, "Emergency Stop Plate", visuals.transform,
            posBoton + Vector3.up * (altoPedestal + 0.015f) * K, rotZona, new Vector3(0.3f, 0.03f, 0.3f), matPlaca);

        GameObject botonRojo = Primitiva(PrimitiveType.Cylinder, "EmergencyStop", visuals.transform,
            posBoton + Vector3.up * (altoPedestal + 0.06f) * K, rotZona, new Vector3(0.16f, 0.03f, 0.16f), matBoton);
        Object.DestroyImmediate(botonRojo.GetComponent<Collider>());
        botonRojo.AddComponent<BoxCollider>(); // se ajusta solo a la malla del botón

        XRSimpleInteractable interactableBoton = botonRojo.AddComponent<XRSimpleInteractable>();
        UnityEventTools.AddVoidPersistentListener(interactableBoton.selectEntered, audio.Play);

        // Permite presionarlo con el dedo (Poke Interactor) empujando hacia abajo,
        // además de seleccionarlo con el rayo o el botón de agarre del control.
        XRPokeFilter poke = botonRojo.AddComponent<XRPokeFilter>();
        poke.pokeConfiguration = new PokeThresholdDatumProperty(new PokeThresholdData
        {
            pokeDirection = PokeAxis.NegativeY
        });
        Etiqueta(g24.transform, "2.4 Botón\ncon alarma", posBoton + Vector3.up * (altoPedestal + 0.75f) * K, rotZona);

        // ==================================================================
        // Actividad 3 · Teletransporte entre plataformas
        // ==================================================================
        int capaTeleport = InteractionLayerMask.GetMask("Teleport");
        if (capaTeleport == 0) capaTeleport = 1 << 31; // capa 31 = "Teleport" en los Starter Assets

        GameObject g3 = Grupo("Teleport Actividad 3", zona.transform);

        // Plataforma de entrada
        Vector3 posEntrada = EnSuelo(zona.transform, new Vector3(-3.8f, 0f, -2.2f));
        GameObject entrada = new GameObject("Teleport Entrada");
        entrada.transform.SetParent(g3.transform, false);
        entrada.transform.SetPositionAndRotation(posEntrada, rotZona);
        BoxCollider triggerEntrada = entrada.AddComponent<BoxCollider>();
        triggerEntrada.isTrigger = true;
        triggerEntrada.center = new Vector3(0f, 1f, 0f);
        triggerEntrada.size = new Vector3(1.4f, 2f, 1.4f);
        PlataformaVisual(entrada.transform, posEntrada, rotZona, matEntrada);
        TeleportationAnchor anclaEntrada = entrada.AddComponent<TeleportationAnchor>();
        anclaEntrada.interactionLayers = capaTeleport;
        VRPlatformTeleporter teletransportador = entrada.AddComponent<VRPlatformTeleporter>();
        teletransportador.playerTag = "Player";
        Etiqueta(g3.transform, "3 Teletransporte\n(párate aquí)", posEntrada + Vector3.up * 1.6f * K, rotZona);

        // Plataforma de destino: un lugar despejado a unos metros de la zona.
        Vector3 posDestino = BuscarDestino(centroZona, dir, ignorar);
        GameObject destino = new GameObject("Teleport Destino");
        Undo.RegisterCreatedObjectUndo(destino, "Crear destino");
        destino.transform.SetParent(g3.transform, false);
        Quaternion mirarZona = Quaternion.LookRotation(Plano(centroZona - posDestino));
        destino.transform.SetPositionAndRotation(posDestino, mirarZona);
        PlataformaVisual(destino.transform, posDestino, mirarZona, matDestino);

        GameObject spawn = new GameObject("Target_SpawnPoint");
        spawn.transform.SetParent(destino.transform, false);
        spawn.transform.SetPositionAndRotation(posDestino + Vector3.up * 0.06f * K, mirarZona);

        TeleportationAnchor anclaDestino = destino.AddComponent<TeleportationAnchor>();
        anclaDestino.teleportAnchorTransform = spawn.transform;
        anclaDestino.interactionLayers = capaTeleport;
        teletransportador.destinationPoint = spawn.transform;
        QuitarCollidersTemporales(temporales);
        // Legible desde el lado de la zona de prácticas.
        Etiqueta(destino.transform, "Destino", posDestino + Vector3.up * 1.6f * K,
            Quaternion.LookRotation(-Plano(centroZona - posDestino)));

        // ==================================================================
        // Jugador VR, Interaction Manager y simulador
        // ==================================================================
        if (Object.FindAnyObjectByType<XRInteractionManager>(FindObjectsInactive.Include) == null)
        {
            GameObject manager = new GameObject("XR Interaction Manager");
            manager.AddComponent<XRInteractionManager>();
            Undo.RegisterCreatedObjectUndo(manager, "Crear XR Interaction Manager");
        }

        XROrigin origen = Object.FindAnyObjectByType<XROrigin>(FindObjectsInactive.Include);
        if (origen == null)
        {
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefabOrigin, escena);
            Undo.RegisterCreatedObjectUndo(go, "Crear XR Origin");
            origen = go.GetComponent<XROrigin>();
        }
        Undo.RecordObject(origen.gameObject, "Configurar XR Origin");
        Undo.RecordObject(origen.transform, "Configurar XR Origin");
        origen.gameObject.SetActive(true);
        origen.gameObject.tag = "Player";
        // El jugador aparece frente a la mesa, mirando hacia ella, y escalado al tamaño del mundo.
        origen.transform.SetPositionAndRotation(EnSuelo(zona.transform, new Vector3(0f, 0f, -2.3f)), rotZona);
        origen.transform.localScale = Vector3.one * Escala;
        EscalaJugadorVR escalaVR = origen.GetComponent<EscalaJugadorVR>();
        if (escalaVR == null) escalaVR = Undo.AddComponent<EscalaJugadorVR>(origen.gameObject);
        escalaVR.escala = Escala;

        if (prefabSimulador != null && BuscarSimulador() == null)
        {
            GameObject sim = (GameObject)PrefabUtility.InstantiatePrefab(prefabSimulador, escena);
            Undo.RegisterCreatedObjectUndo(sim, "Crear simulador XR");
        }
        GameObject simulador = BuscarSimulador();
        if (simulador != null)
        {
            Undo.RecordObject(simulador, "Activar simulador");
            simulador.SetActive(true);
        }

        if (ajolote != null)
        {
            Undo.RecordObject(ajolote, "Desactivar ajolote");
            ajolote.SetActive(false);
        }
        AtajosDeTeclado(false);

        Undo.CollapseUndoOperations(grupoUndo);
        EditorSceneManager.MarkSceneDirty(escena);
        Selection.activeGameObject = zona;
        if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.FrameSelected();

        string aviso = despejado ? "" :
            "\n\nAVISO: no encontré un espacio totalmente libre; revisa que la zona no choque con casas o árboles.";
        EditorUtility.DisplayDialog("Vecindario VR",
            "Listo. Se creó '" + NombreZona + "' cerca del punto de inicio del ajolote, con las 5 actividades\n" +
            "y todo escalado x" + Escala + " para que coincida con el tamaño del vecindario.\n\n" +
            "• El ajolote quedó DESACTIVADO y el XR Origin ocupa su lugar.\n" +
            (simulador != null ? "• Se agregó el XR Interaction Simulator para probar sin visor.\n" : "") +
            "• Guarda la escena (Ctrl+S) y presiona Play.\n\n" +
            "Para volver al juego de escritorio: Vecindario VR > Usar jugador de escritorio." + aviso,
            "OK");
    }

    // ------------------------------------------------------------------
    // Cambiar entre jugador VR y jugador de escritorio
    // ------------------------------------------------------------------

    [MenuItem(Menu + "Usar jugador VR (XR Origin)", priority = 20)]
    public static void UsarJugadorVR() => CambiarModo(true);

    [MenuItem(Menu + "Usar jugador de escritorio (ajolote)", priority = 21)]
    public static void UsarJugadorEscritorio() => CambiarModo(false);

    internal static void CambiarModo(bool vr)
    {
        GameObject ajolote = BuscarPorComponente("JugadorAjolote");
        XROrigin[] origenes = Object.FindObjectsByType<XROrigin>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        GameObject simulador = BuscarSimulador();

        if (vr && origenes.Length == 0)
        {
            EditorUtility.DisplayDialog("Vecindario VR",
                "No hay XR Origin en la escena. Usa primero 'Vecindario VR > 2. Crear mecánicas VR'.", "OK");
            return;
        }

        Undo.SetCurrentGroupName(vr ? "Usar jugador VR" : "Usar jugador de escritorio");
        if (ajolote != null) { Undo.RecordObject(ajolote, "Modo"); ajolote.SetActive(!vr); }
        foreach (XROrigin o in origenes) { Undo.RecordObject(o.gameObject, "Modo"); o.gameObject.SetActive(vr); }
        if (simulador != null) { Undo.RecordObject(simulador, "Modo"); simulador.SetActive(vr); }
        AtajosDeTeclado(!vr);

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log(vr ? "[Vecindario VR] Jugador VR activado." : "[Vecindario VR] Jugador de escritorio (ajolote) activado.");
    }

    /// <summary>
    /// IrMapa (E), BackMenuBtn (Q) y VolverJuego (R) usan teclas que el XR Interaction Simulator
    /// necesita para moverse. En modo VR se desactivan sus Update (los botones de UI siguen funcionando).
    /// </summary>
    internal static void AtajosDeTeclado(bool activos)
    {
        string[] tipos = { "IrMapa", "BackMenuBtn", "VolverJuego" };
        foreach (Transform t in TodosLosObjetos())
        {
            foreach (MonoBehaviour mb in t.GetComponents<MonoBehaviour>())
            {
                if (mb == null || System.Array.IndexOf(tipos, mb.GetType().Name) < 0) continue;
                Undo.RecordObject(mb, "Atajos de teclado");
                mb.enabled = activos;
            }
        }
    }

    // ------------------------------------------------------------------
    // Utilidades
    // ------------------------------------------------------------------

    internal static XRGrabInteractable HacerAgarrable(GameObject go, float masa, CollisionDetectionMode deteccion)
    {
        Rigidbody rb = go.GetComponent<Rigidbody>();
        if (rb == null) rb = go.AddComponent<Rigidbody>();
        rb.mass = masa;
        rb.useGravity = true;
        rb.isKinematic = false;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = deteccion;

        XRGrabInteractable grab = go.GetComponent<XRGrabInteractable>();
        if (grab == null) grab = go.AddComponent<XRGrabInteractable>();
        return grab;
    }

    internal static void Reaparecer(GameObject go)
    {
        ReaparecerSiCae r = go.GetComponent<ReaparecerSiCae>();
        if (r == null) r = go.AddComponent<ReaparecerSiCae>();
        r.alturaMinima = 3f * Escala;
        r.distanciaMaxima = 25f * Escala;
    }

    internal static GameObject Grupo(string nombre, Transform padre)
    {
        GameObject go = new GameObject(nombre);
        go.transform.SetParent(padre, false);
        return go;
    }

    internal static GameObject Primitiva(PrimitiveType tipo, string nombre, Transform padre, Vector3 pos, Quaternion rot,
        Vector3 escala, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(tipo);
        go.name = nombre;
        go.transform.SetParent(padre, false);
        go.transform.SetPositionAndRotation(pos, rot);
        go.transform.localScale = escala;
        if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    internal static void PlataformaVisual(Transform padre, Vector3 pos, Quaternion rot, Material mat)
    {
        GameObject visual = Primitiva(PrimitiveType.Cylinder, "Visuals", padre, pos + Vector3.up * 0.03f * padre.lossyScale.y, rot,
            new Vector3(1.4f, 0.03f, 1.4f), mat);
        Object.DestroyImmediate(visual.GetComponent<Collider>());
        visual.AddComponent<BoxCollider>(); // collider sólido para que el rayo de teletransporte la detecte
    }

    /// <summary>
    /// Instancia un modelo, lo escala a 'tamano' (su dimensión mayor), reemplaza sus colliders por un
    /// Box Collider ajustado y lo apoya con su base en 'pos'. Devuelve el desplazamiento base→pivote.
    /// </summary>
    internal static GameObject Modelo(string ruta, string nombre, float tamano, bool dinamico, PrimitiveType respaldo,
        Material matRespaldo, Transform padre, Vector3 pos, Quaternion rot, out Vector3 baseAPivote)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ruta);
        GameObject go;
        if (prefab != null)
        {
            go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        }
        else
        {
            Debug.LogWarning($"[Vecindario VR] No se encontró {ruta}; se usará una figura simple.");
            go = GameObject.CreatePrimitive(respaldo);
            go.GetComponent<Renderer>().sharedMaterial = matRespaldo;
        }

        go.name = nombre;
        go.transform.SetParent(padre, false);
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

        foreach (Rigidbody r in go.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(r);
        foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

        Bounds b = Limites(go);
        float mayor = Mathf.Max(b.size.x, b.size.y, b.size.z);
        if (mayor > 0.0001f) go.transform.localScale *= tamano / mayor;

        b = Limites(go);
        BoxCollider box = go.AddComponent<BoxCollider>();
        Vector3 s = go.transform.lossyScale;
        box.center = go.transform.InverseTransformPoint(b.center);
        box.size = new Vector3(b.size.x / s.x, b.size.y / s.y, b.size.z / s.z);

        // Desplazamiento desde la base (centro inferior) hasta el pivote del objeto.
        baseAPivote = go.transform.position - new Vector3(b.center.x, b.min.y, b.center.z);
        go.transform.SetPositionAndRotation(pos + rot * baseAPivote + Vector3.up * (dinamico ? 0.01f : 0f), rot);
        return go;
    }

    internal static Bounds Limites(GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one * 0.1f);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    internal static void Etiqueta(Transform padre, string texto, Vector3 pos, Quaternion rot)
    {
        GameObject go = new GameObject("Etiqueta");
        go.transform.SetParent(padre, false);
        go.transform.SetPositionAndRotation(pos, rot);
        TextMeshPro tmp = go.AddComponent<TextMeshPro>();
        tmp.text = texto;
        tmp.fontSize = 2.2f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;
        tmp.rectTransform.sizeDelta = new Vector2(2.2f, 0.8f);
    }

    internal static Vector3 EnSuelo(Transform zona, Vector3 local)
    {
        // 'local' está en las unidades del objeto (respeta su escala).
        Vector3 w = zona.TransformPoint(new Vector3(local.x, 0f, local.z));
        w.y = Suelo(w) + local.y * zona.lossyScale.y;
        return w;
    }

    /// <summary>Altura del suelo: terreno, o una calle/acera que esté ligeramente por encima.</summary>
    internal static float Suelo(Vector3 p)
    {
        float alto = float.NegativeInfinity;
        foreach (Terrain t in Terrain.activeTerrains)
        {
            Vector3 tp = t.transform.position;
            Vector3 tam = t.terrainData.size;
            if (p.x >= tp.x && p.x <= tp.x + tam.x && p.z >= tp.z && p.z <= tp.z + tam.z)
                alto = Mathf.Max(alto, t.SampleHeight(p) + tp.y);
        }

        if (Physics.Raycast(new Vector3(p.x, p.y + 50f, p.z), Vector3.down, out RaycastHit hit, 200f, ~0,
                QueryTriggerInteraction.Ignore))
        {
            if (float.IsNegativeInfinity(alto) || (hit.point.y >= alto - 0.05f && hit.point.y - alto < 0.5f))
                alto = hit.point.y;
        }

        return float.IsNegativeInfinity(alto) ? p.y : alto;
    }

    /// <summary>
    /// Las montañas (mountain_Snow_000) y algunas casas son solo modelos, sin collider, así que las
    /// revisiones de espacio libre no las "ven". Mientras se construye, se les ponen MeshColliders
    /// temporales (no se guardan en la escena). Quitarlos con <see cref="QuitarCollidersTemporales"/>.
    /// </summary>
    internal static List<Collider> CollidersTemporales()
    {
        var hechos = new HashSet<MeshFilter>();
        var lista = new List<Collider>();
        foreach (Transform t in TodosLosObjetos())
        {
            string n = t.name.ToLowerInvariant();
            bool obstaculo = n.Contains("mountain") || n.Contains("montana") || EsCasa(t);
            if (!obstaculo) continue;
            foreach (MeshFilter mf in t.GetComponentsInChildren<MeshFilter>(false))
            {
                if (mf.sharedMesh == null || !hechos.Add(mf) || mf.GetComponent<Collider>() != null) continue;
                MeshCollider mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.hideFlags = HideFlags.DontSave;
                mc.sharedMesh = mf.sharedMesh;
                lista.Add(mc);
            }
        }
        Physics.SyncTransforms();
        return lista;
    }

    internal static void QuitarCollidersTemporales(List<Collider> lista)
    {
        if (lista == null) return;
        foreach (Collider c in lista)
            if (c != null) Object.DestroyImmediate(c);
        lista.Clear();
        Physics.SyncTransforms();
    }

    /// <summary>¿Es la raíz de una casa del vecindario (House1, House2...)?</summary>
    internal static bool EsCasa(Transform t)
    {
        return System.Text.RegularExpressions.Regex.IsMatch(t.name, @"^House\s*\d+$") &&
               (t.parent == null || !System.Text.RegularExpressions.Regex.IsMatch(t.parent.name, @"^House\s*\d+$"));
    }

    /// <summary>Altura del terreno en (x, z), o NaN si no hay terreno ahí.</summary>
    internal static float AlturaTerreno(Vector3 p)
    {
        foreach (Terrain t in Terrain.activeTerrains)
        {
            Vector3 tp = t.transform.position;
            Vector3 tam = t.terrainData.size;
            if (p.x >= tp.x && p.x <= tp.x + tam.x && p.z >= tp.z && p.z <= tp.z + tam.z)
                return t.SampleHeight(p) + tp.y;
        }
        return float.NaN;
    }

    /// <summary>
    /// ¿El terreno bajo el rectángulo es casi plano y a la altura del pueblo (no en cerros ni montañas)?
    /// </summary>
    internal static bool TerrenoParejo(Vector3 centro, Vector3 mitad, Quaternion rot, float alturaBase, float tolerancia)
    {
        if (Terrain.activeTerrains.Length == 0) return true;
        float min = float.PositiveInfinity, max = float.NegativeInfinity;
        for (int i = -2; i <= 2; i++)
        {
            for (int j = -2; j <= 2; j++)
            {
                float h = AlturaTerreno(centro + rot * new Vector3(mitad.x * i * 0.5f, 0f, mitad.z * j * 0.5f));
                if (float.IsNaN(h)) return false;
                min = Mathf.Min(min, h);
                max = Mathf.Max(max, h);
            }
        }
        return max - min <= tolerancia && max - alturaBase <= tolerancia * 1.5f && alturaBase - min <= tolerancia * 1.5f;
    }

    internal static bool Despejado(Vector3 centroSuelo, Vector3 mitad, Quaternion rot, HashSet<Collider> ignorar)
    {
        Collider[] cs = Physics.OverlapBox(centroSuelo + Vector3.up * (mitad.y + 0.35f), mitad, rot, ~0,
            QueryTriggerInteraction.Ignore);
        foreach (Collider c in cs)
        {
            if (c is TerrainCollider || ignorar.Contains(c)) continue;
            return false;
        }
        return true;
    }

    internal static Vector3 BuscarDestino(Vector3 centroZona, Vector3 dir, HashSet<Collider> ignorar)
    {
        foreach (float dist in new[] { 15f * Escala, 20f * Escala, 11f * Escala })
        {
            foreach (float ang in new[] { 0f, 45f, -45f, 90f, -90f, 135f, -135f })
            {
                Vector3 p = centroZona + Quaternion.Euler(0f, ang, 0f) * dir * dist;
                p.y = Suelo(p);
                if (Despejado(p, new Vector3(1.2f, 0.9f, 1.2f) * Escala, Quaternion.identity, ignorar)) return p;
            }
        }

        Vector3 r = centroZona + dir * 15f * Escala;
        r.y = Suelo(r);
        Debug.LogWarning("[Vecindario VR] No encontré un lugar libre para 'Teleport Destino'; muévelo manualmente si queda dentro de algo.");
        return r;
    }

    internal static Vector3 Plano(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude < 0.0001f ? Vector3.forward : v.normalized;
    }

    internal static Material Mat(string nombre, Color color, float suavidad = 0.3f, bool emisivo = false)
    {
        CrearCarpeta(CarpetaMat);
        string ruta = $"{CarpetaMat}/{nombre}.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (m == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, ruta);
        }

        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        if (m.HasProperty("_Color")) m.SetColor("_Color", color);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", suavidad);
        if (emisivo && m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetColor("_EmissionColor", color * 0.5f);
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    internal static PhysicsMaterial MatFisico(string nombre, float rebote)
    {
        CrearCarpeta(CarpetaMat);
        string ruta = $"{CarpetaMat}/{nombre}.asset";
        PhysicsMaterial m = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(ruta);
        if (m == null)
        {
            m = new PhysicsMaterial(nombre);
            AssetDatabase.CreateAsset(m, ruta);
        }
        m.bounciness = rebote;
        m.bounceCombine = PhysicsMaterialCombine.Maximum;
        m.dynamicFriction = 0.5f;
        m.staticFriction = 0.5f;
        EditorUtility.SetDirty(m);
        return m;
    }

    internal static void CrearCarpeta(string ruta)
    {
        if (AssetDatabase.IsValidFolder(ruta)) return;
        string padre = Path.GetDirectoryName(ruta).Replace('\\', '/');
        CrearCarpeta(padre);
        AssetDatabase.CreateFolder(padre, Path.GetFileName(ruta));
    }

    internal static GameObject BuscarPrefab(string nombre)
    {
        string[] carpetas = AssetDatabase.IsValidFolder("Assets/Samples") ? new[] { "Assets/Samples" } : new[] { "Assets" };
        string palabra = nombre.Split(' ')[0];
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab " + palabra, carpetas))
        {
            string ruta = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileNameWithoutExtension(ruta) == nombre)
                return AssetDatabase.LoadAssetAtPath<GameObject>(ruta);
        }
        return null;
    }

    internal static IEnumerable<Transform> TodosLosObjetos()
    {
        foreach (GameObject raiz in SceneManager.GetActiveScene().GetRootGameObjects())
            foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
                yield return t;
    }

    internal static GameObject BuscarPorNombre(string nombre)
    {
        foreach (Transform t in TodosLosObjetos())
            if (t.name == nombre) return t.gameObject;
        return null;
    }

    internal static GameObject BuscarPorComponente(string tipo)
    {
        foreach (Transform t in TodosLosObjetos())
            foreach (MonoBehaviour mb in t.GetComponents<MonoBehaviour>())
                if (mb != null && mb.GetType().Name == tipo) return t.gameObject;
        return null;
    }

    internal static GameObject BuscarSimulador()
    {
        foreach (string n in NombresSimulador)
        {
            GameObject go = BuscarPorNombre(n);
            if (go != null) return go;
        }
        return null;
    }
}
