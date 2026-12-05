using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using S = VecindarioVRSetup;

/// <summary>
/// Interior del eco-bus de viaje. Los modelos descargados suelen ser sólo la "cáscara" exterior: sus caras se
/// dibujan por un lado, así que desde adentro todo se ve transparente. Aquí se arma por dentro un piso, paredes
/// con ventanales abiertos (por donde se ve el exterior), techo con luz, asientos, tubos, cabina y un letrero.
/// Se llama sola desde el menú 4; el menú "Agregar interior al eco-bus" la rehace sin tocar la ruta.
/// </summary>
public static class VecindarioEcoBusInterior
{
    private const float K = S.Escala;
    private const string NombreInterior = "Interior";
    private const float PuertaZ = 11f * 0.3f; // centro de la puerta (m humanos desde el centro del autobús), igual que la plataforma
    private const float MitadPuerta = 0.7f;

    [MenuItem(S.Menu + "Agregar interior al eco-bus", priority = 5)]
    public static void Menu()
    {
        GameObject bus = S.BuscarPorNombre(VecindarioEcoBusSetup.NombreBusViaje);
        if (bus == null)
        {
            EditorUtility.DisplayDialog("Vecindario VR", "No encontré 'Eco-bus (viaje)'. Primero usa el menú 4. Cambiar a eco-bus.", "OK");
            return;
        }
        Undo.SetCurrentGroupName("Interior del eco-bus");
        int grupo = Undo.GetCurrentGroup();
        string error = Crear(bus.transform);
        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorUtility.DisplayDialog("Vecindario VR", error ?? "Listo: el eco-bus ya tiene interior. Guarda la escena (Ctrl+S) y prueba.", "OK");
    }

    /// <summary>Crea (o rehace) el hijo "Interior" del autobús. Devuelve un mensaje de error o null.</summary>
    internal static string Crear(Transform bus)
    {
        Transform modelo = bus.Find("Modelo");
        if (modelo == null) return "El eco-bus no tiene el hijo 'Modelo'.";

        Transform viejo = bus.Find(NombreInterior);
        if (viejo != null) Undo.DestroyObjectImmediate(viejo.gameObject);

        // Medidas del modelo en metros humanos, en los ejes del autobús (x = derecha, z = frente).
        Quaternion rot = bus.rotation;
        bus.rotation = Quaternion.identity;
        Bounds b = S.Limites(modelo.gameObject);
        bus.rotation = rot;
        Vector3 min = (b.min - bus.position) / K, max = (b.max - bus.position) / K;
        float alto = max.y - min.y;

        float piso = Mathf.Clamp(0.75f, 0.35f, alto - 2.3f);
        float techo = max.y - 0.3f;
        float pared = Mathf.Max(max.x, -min.x) - 0.12f;  // media anchura por dentro
        float frente = max.z - 0.25f, atras = min.z + 0.25f;
        float largo = frente - atras, centroZ = (frente + atras) * 0.5f;
        float alfeizar = piso + 0.65f;                   // donde empiezan las ventanas
        float dintel = Mathf.Max(alfeizar + 0.8f, techo - 0.35f);

        Material mPiso = S.Mat("VR_BusPiso", new Color(0.22f, 0.25f, 0.28f), 0.2f);
        Material mPared = S.Mat("VR_BusParedInt", new Color(0.9f, 0.92f, 0.9f), 0.4f);
        Material mVerde = S.Mat("VR_VerdeEco", new Color(0.15f, 0.6f, 0.25f), 0.5f);
        Material mAsiento = S.Mat("VR_BusAsiento", new Color(0.1f, 0.45f, 0.55f), 0.3f);
        Material mTubo = S.Mat("VR_BusTubo", new Color(0.95f, 0.8f, 0.15f), 0.7f);
        Material mOscuro = S.Mat("VR_BusTablero", new Color(0.12f, 0.12f, 0.13f), 0.4f);
        Material mLuz = S.Mat("VR_BusLuz", new Color(1f, 0.97f, 0.88f), 0.5f, true);

        GameObject interior = S.Grupo(NombreInterior, bus);
        Undo.RegisterCreatedObjectUndo(interior, "Interior del eco-bus");
        Transform t = interior.transform;
        t.localPosition = Vector3.zero;
        t.localRotation = Quaternion.identity;
        Vector3 escalaBus = bus.lossyScale;
        t.localScale = new Vector3(K / escalaBus.x, K / escalaBus.y, K / escalaBus.z); // dentro: metros humanos

        void Caja(string n, Vector3 c, Vector3 tam, Material m) => Pieza(PrimitiveType.Cube, n, t, c, tam, m, Quaternion.identity);
        void Tubo(string n, Vector3 c, float largoTubo, Quaternion giro) =>
            Pieza(PrimitiveType.Cylinder, n, t, c, new Vector3(0.04f, largoTubo * 0.5f, 0.04f), mTubo, giro);

        // --- Piso y techo ---
        Caja("Piso", new Vector3(0f, piso - 0.15f, centroZ), new Vector3(pared * 2f, 0.3f, largo), mPiso);
        Caja("Franja del pasillo", new Vector3(0f, piso + 0.005f, centroZ), new Vector3(0.5f, 0.01f, largo - 0.4f), mVerde);
        Caja("Techo", new Vector3(0f, techo + 0.04f, centroZ), new Vector3(pared * 2f, 0.08f, largo), mPared);
        Caja("Luz del techo", new Vector3(0f, techo - 0.005f, centroZ), new Vector3(0.35f, 0.02f, largo - 1f), mLuz);

        // --- Paredes laterales: parte baja, ventanales abiertos con columnas, parte alta ---
        float altoBajo = alfeizar - piso, altoAlto = techo - dintel;
        foreach (int lado in new[] { -1, 1 })
        {
            float x = lado * pared;
            bool conPuerta = lado == 1;
            string nl = lado < 0 ? "izq" : "der";
            if (conPuerta)
            {
                float zp0 = PuertaZ - MitadPuerta, zp1 = PuertaZ + MitadPuerta;
                if (zp0 > atras) Caja($"Pared baja {nl} 1", new Vector3(x, piso + altoBajo * 0.5f, (atras + zp0) * 0.5f), new Vector3(0.06f, altoBajo, zp0 - atras), mPared);
                if (zp1 < frente) Caja($"Pared baja {nl} 2", new Vector3(x, piso + altoBajo * 0.5f, (zp1 + frente) * 0.5f), new Vector3(0.06f, altoBajo, frente - zp1), mPared);
                // Marco de la puerta
                Tubo("Pasamanos puerta 1", new Vector3(x - 0.08f, piso + 0.9f, zp0 + 0.05f), 1.8f, Quaternion.identity);
                Tubo("Pasamanos puerta 2", new Vector3(x - 0.08f, piso + 0.9f, zp1 - 0.05f), 1.8f, Quaternion.identity);
            }
            else
            {
                Caja($"Pared baja {nl}", new Vector3(x, piso + altoBajo * 0.5f, centroZ), new Vector3(0.06f, altoBajo, largo), mPared);
            }
            Caja($"Franja verde {nl}", new Vector3(x - lado * 0.035f, alfeizar - 0.06f, centroZ), new Vector3(0.01f, 0.12f, largo), mVerde);
            Caja($"Pared alta {nl}", new Vector3(x, dintel + altoAlto * 0.5f, centroZ), new Vector3(0.06f, altoAlto, largo), mPared);

            // Columnas entre ventanas (no en la puerta)
            int columnas = Mathf.Max(2, Mathf.RoundToInt(largo / 1.4f));
            for (int i = 0; i <= columnas; i++)
            {
                float z = Mathf.Lerp(atras + 0.05f, frente - 0.05f, i / (float)columnas);
                if (conPuerta && Mathf.Abs(z - PuertaZ) < MitadPuerta + 0.1f) continue;
                Caja($"Columna {nl} {i}", new Vector3(x, (alfeizar + dintel) * 0.5f, z), new Vector3(0.07f, dintel - alfeizar, 0.1f), mPared);
            }

            // Barra para sostenerse a lo largo del techo
            Tubo($"Barra techo {nl}", new Vector3(lado * 0.45f, techo - 0.25f, centroZ), largo - 0.6f, Quaternion.Euler(90f, 0f, 0f));
        }

        // --- Frente: tablero, parabrisas abierto, dintel con letrero ---
        Caja("Tablero", new Vector3(0f, piso + 0.45f, frente - 0.25f), new Vector3(pared * 2f, 0.9f, 0.5f), mOscuro);
        Caja("Dintel frontal", new Vector3(0f, dintel + altoAlto * 0.5f, frente), new Vector3(pared * 2f, altoAlto, 0.06f), mPared);
        Caja("Poste parabrisas izq", new Vector3(-pared + 0.05f, (piso + 0.9f + dintel) * 0.5f, frente), new Vector3(0.1f, dintel - piso - 0.9f, 0.08f), mPared);
        Caja("Poste parabrisas der", new Vector3(pared - 0.05f, (piso + 0.9f + dintel) * 0.5f, frente), new Vector3(0.1f, dintel - piso - 0.9f, 0.08f), mPared);

        // Cabina del conductor (adelante a la izquierda) con volante
        float xCond = -pared + 0.55f, zCond = frente - 1.1f;
        Asiento("Asiento conductor", t, new Vector3(xCond, piso, zCond), 0.5f, mOscuro);
        Pieza(PrimitiveType.Cylinder, "Volante", t, new Vector3(xCond, piso + 1.0f, frente - 0.6f), new Vector3(0.38f, 0.015f, 0.38f), mOscuro,
            Quaternion.Euler(-55f, 0f, 0f));
        Caja("Mampara conductor", new Vector3(xCond + 0.35f, piso + 0.6f, zCond - 0.4f), new Vector3(0.6f, 1.2f, 0.04f), mPared);

        // --- Atrás: pared baja, ventanal y dintel ---
        Caja("Pared trasera baja", new Vector3(0f, piso + altoBajo * 0.5f, atras), new Vector3(pared * 2f, altoBajo, 0.06f), mPared);
        Caja("Dintel trasero", new Vector3(0f, dintel + altoAlto * 0.5f, atras), new Vector3(pared * 2f, altoAlto, 0.06f), mPared);

        // --- Asientos: dobles a los dos lados del pasillo, desde atrás hasta la cabina (izq) o la puerta (der) ---
        float anchoFila = Mathf.Clamp(pared - 0.35f, 0.45f, 0.95f);
        bool dobles = anchoFila >= 0.85f;
        foreach (int lado in new[] { -1, 1 })
        {
            float limite = lado < 0 ? zCond - 0.8f : PuertaZ - MitadPuerta - 0.5f;
            int fila = 0;
            for (float z = atras + 0.5f; z <= limite; z += 0.85f, fila++)
            {
                float xBase = lado * (pared - anchoFila * 0.5f - 0.03f);
                if (dobles)
                {
                    Asiento($"Asiento {(lado < 0 ? "izq" : "der")} {fila}a", t, new Vector3(xBase - 0.23f, piso, z), 0.44f, mAsiento);
                    Asiento($"Asiento {(lado < 0 ? "izq" : "der")} {fila}b", t, new Vector3(xBase + 0.23f, piso, z), 0.44f, mAsiento);
                }
                else
                {
                    Asiento($"Asiento {(lado < 0 ? "izq" : "der")} {fila}", t, new Vector3(xBase, piso, z), anchoFila * 0.9f, mAsiento);
                }
                if (fila % 2 == 1)
                    Tubo($"Tubo {(lado < 0 ? "izq" : "der")} {fila}", new Vector3(lado * (pared - anchoFila - 0.08f), (piso + techo) * 0.5f, z + 0.3f),
                        techo - piso, Quaternion.identity);
            }
        }

        // --- Letrero interior ---
        var letrero = new GameObject("Letrero interior");
        letrero.transform.SetParent(t, false);
        letrero.transform.localPosition = new Vector3(0f, dintel + altoAlto * 0.5f, frente - 0.04f);
        letrero.transform.localRotation = Quaternion.identity;
        TextMeshPro tmp = letrero.AddComponent<TextMeshPro>();
        tmp.text = "<b>ECO-BUS</b>  100% eléctrico\n<size=70%>Cargado con energía solar y eólica · Próxima parada: Inicio</size>";
        tmp.fontSize = 1.1f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(0.1f, 0.5f, 0.2f);
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.rectTransform.sizeDelta = new Vector2(pared * 2f - 0.3f, Mathf.Max(0.2f, altoAlto - 0.05f));
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 0.3f;
        tmp.fontSizeMax = 1.1f;

        // --- Luz interior (sin sombras) ---
        var luz = new GameObject("Luz interior");
        luz.transform.SetParent(t, false);
        luz.transform.localPosition = new Vector3(0f, techo - 0.3f, centroZ);
        Light l = luz.AddComponent<Light>();
        l.type = LightType.Point;
        l.range = largo * 0.75f * K;
        l.intensity = 1.5f;
        l.color = new Color(1f, 0.96f, 0.88f);
        l.shadows = LightShadows.None;

        // El jugador va de pie en el pasillo, sobre el piso nuevo.
        Transform asiento = bus.Find("Asiento");
        if (asiento != null)
        {
            Undo.RecordObject(asiento, "Altura del asiento");
            Vector3 p = asiento.localPosition;
            p.x = 0f;
            p.y = piso * K / escalaBus.y;
            asiento.localPosition = p;
        }
        return null;
    }

    private static void Asiento(string n, Transform t, Vector3 baseSuelo, float ancho, Material m)
    {
        Pieza(PrimitiveType.Cube, n + " base", t, baseSuelo + new Vector3(0f, 0.42f, 0f), new Vector3(ancho, 0.1f, 0.45f), m, Quaternion.identity);
        Pieza(PrimitiveType.Cube, n + " respaldo", t, baseSuelo + new Vector3(0f, 0.75f, -0.21f), new Vector3(ancho, 0.6f, 0.07f), m,
            Quaternion.Euler(-8f, 0f, 0f));
        Pieza(PrimitiveType.Cube, n + " pata", t, baseSuelo + new Vector3(0f, 0.19f, 0f), new Vector3(ancho * 0.3f, 0.38f, 0.3f),
            S.Mat("VR_BusTablero", new Color(0.12f, 0.12f, 0.13f), 0.4f), Quaternion.identity);
    }

    private static void Pieza(PrimitiveType tipo, string n, Transform padre, Vector3 pos, Vector3 escala, Material m, Quaternion giro)
    {
        GameObject go = GameObject.CreatePrimitive(tipo);
        go.name = n;
        go.transform.SetParent(padre, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = giro;
        go.transform.localScale = escala;
        Object.DestroyImmediate(go.GetComponent<Collider>()); // el autobús se mueve con el jugador adentro: sin choques
        Renderer r = go.GetComponent<Renderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
    }
}
