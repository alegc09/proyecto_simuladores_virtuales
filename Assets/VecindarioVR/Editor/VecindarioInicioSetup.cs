using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using S = VecindarioVRSetup;

/// <summary>
/// Menú "Vecindario VR > 5. Poner el inicio en la casa seleccionada": coloca al jugador (VR y de escritorio)
/// dentro de la casa elegida, mirando hacia adentro, y traza las flechas desde su salida hasta la Bienvenida.
/// La salida se detecta sola: es el lado de la casa sin pared.
/// </summary>
public static class VecindarioInicioSetup
{
    private const float K = S.Escala;

    [MenuItem(S.Menu + "5. Poner el inicio en la casa seleccionada", priority = 6)]
    public static void PonerInicio()
    {
        // La casa puede ser un solo objeto o varias piezas seleccionadas (pisos, paredes, techo, fotos...).
        var piezas = new List<GameObject>();
        foreach (GameObject go in Selection.gameObjects)
            if (go != null && !EditorUtility.IsPersistent(go)) piezas.Add(go);
        if (piezas.Count == 0)
        {
            EditorUtility.DisplayDialog("Vecindario VR",
                "Selecciona en la ventana Hierarchy la casa del equipo: el objeto que la agrupa o todas sus piezas " +
                "(pisos, paredes, techo y fotos, con Ctrl+clic) y vuelve a usar este menú.", "OK");
            return;
        }
        string nombreCasa = piezas.Count == 1 ? piezas[0].name : $"la casa ({piezas.Count} piezas)";
        // Orientación de la casa: la de un piso si hay, si no la de la primera pieza.
        GameObject referencia = piezas.Find(p => p.name.ToLowerInvariant().Contains("floor")) ?? piezas[0];

        GameObject raiz = S.BuscarPorNombre(VecindarioRecorridoSetup.NombreRecorrido);
        GameObject zona = S.BuscarPorNombre(S.NombreZona);
        Estacion est0 = null;
        if (raiz != null)
            foreach (Estacion e in raiz.GetComponentsInChildren<Estacion>(true))
                if (e.numero == 0) est0 = e;
        if (raiz == null || zona == null || est0 == null)
        {
            EditorUtility.DisplayDialog("Vecindario VR", "No encontré el recorrido ecológico o la estación 0 en la escena abierta.", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Poner inicio en la casa");
        int grupo = Undo.GetCurrentGroup();
        List<Collider> temporales = S.CollidersTemporales();
        var propiosCasa = new HashSet<Collider>();
        var mallas = new List<MeshFilter>();
        foreach (GameObject p in piezas)
        {
            propiosCasa.UnionWith(p.GetComponentsInChildren<Collider>());
            mallas.AddRange(p.GetComponentsInChildren<MeshFilter>());
        }
        foreach (MeshFilter mf in mallas)
        {
            if (mf.sharedMesh == null || mf.GetComponent<Collider>() != null) continue;
            MeshCollider mc = mf.gameObject.AddComponent<MeshCollider>();
            mc.hideFlags = HideFlags.DontSave;
            mc.sharedMesh = mf.sharedMesh;
            temporales.Add(mc);
            propiosCasa.Add(mc);
        }
        Physics.SyncTransforms();

        string avisos = "";
        try
        {
            Bounds b = S.Limites(piezas[0]);
            foreach (GameObject p in piezas) b.Encapsulate(S.Limites(p));
            Vector3 centro = b.center;
            // Piso: rayo hacia abajo desde dentro de la casa (debajo del techo); si no hay piso, el terreno.
            centro.y = S.Suelo(centro);
            float mejorPiso = float.NegativeInfinity;
            foreach (RaycastHit h in Physics.RaycastAll(new Vector3(b.center.x, b.min.y + 1.5f * K, b.center.z), Vector3.down,
                         3f * K, ~0, QueryTriggerInteraction.Ignore))
                if (propiosCasa.Contains(h.collider) && h.point.y > mejorPiso) mejorPiso = h.point.y;
            if (!float.IsNegativeInfinity(mejorPiso) && mejorPiso > centro.y) centro.y = mejorPiso;

            // --- Salida: el lado de la casa (según su orientación) donde un rayo desde el centro no choca con pared ---
            Quaternion giro = Quaternion.Euler(0f, referencia.transform.eulerAngles.y, 0f);
            Vector3 alto = Vector3.up * 1.2f * K;
            Vector3 salida = giro * Vector3.forward;
            float mejor = -1f, fondoSalida = 0f;
            foreach (Vector3 d in new[] { giro * Vector3.forward, giro * Vector3.back, giro * Vector3.right, giro * Vector3.left })
            {
                float extension = Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(d.x), Mathf.Abs(d.y), Mathf.Abs(d.z))));
                float max = extension * 1.5f + 1f * K;
                float choque = float.PositiveInfinity;
                foreach (RaycastHit h in Physics.RaycastAll(centro + alto, d, max, ~0, QueryTriggerInteraction.Ignore))
                    if (propiosCasa.Contains(h.collider)) choque = Mathf.Min(choque, h.distance);
                float puntaje = float.IsPositiveInfinity(choque) ? 1e6f : choque;
                if (puntaje > mejor)
                {
                    mejor = puntaje;
                    salida = d;
                    fondoSalida = extension;
                }
            }
            if (mejor < 1e6f) avisos += "• No encontré un lado sin pared; usé el lado con la pared más lejana como salida.\n";

            // --- Jugadores: en el centro de la casa, mirando hacia adentro (a la pared del fondo, con la información) ---
            Quaternion rotInicio = Quaternion.LookRotation(-salida);
            int movidos = 0;
            foreach (XROrigin xr in Object.FindObjectsByType<XROrigin>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!xr.gameObject.scene.IsValid()) continue;
                Undo.RecordObject(xr.transform, "Mover inicio");
                xr.transform.SetPositionAndRotation(centro, rotInicio);
                movidos++;
            }
            foreach (CharacterController cc in Object.FindObjectsByType<CharacterController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (cc.GetComponent<XROrigin>() != null || cc.GetComponent("JugadorAjolote") == null) continue;
                Undo.RecordObject(cc.transform, "Mover inicio");
                cc.transform.SetPositionAndRotation(centro + Vector3.up * 0.05f * K, rotInicio);
                movidos++;
            }
            if (movidos == 0) avisos += "• No encontré al jugador (XR Origin ni el ajolote) en la escena.\n";

            // --- Flechas: del interior a la salida y de ahí hasta la Bienvenida ---
            Vector3 interior = centro + salida * fondoSalida * 0.3f;
            Vector3 afuera = centro + salida * (fondoSalida + 2.5f * K);
            afuera.y = S.Suelo(afuera);

            float alturaPueblo = S.AlturaTerreno(zona.transform.position);
            if (float.IsNaN(alturaPueblo)) alturaPueblo = zona.transform.position.y;
            var ignorar = new HashSet<Collider>(raiz.GetComponentsInChildren<Collider>(true));
            ignorar.UnionWith(zona.GetComponentsInChildren<Collider>(true));
            var buscador = new CaminosRecorrido(1.5f * K, 0.5f * K, 2f * K, alturaPueblo, 0.8f * K, ignorar,
                VecindarioEcoBusSetup.DetectorArboles());
            List<Vector3> medio = buscador.Buscar(afuera, est0.transform.position);
            if (medio == null)
            {
                medio = new List<Vector3>();
                avisos += "• No encontré un camino libre de la casa a la Bienvenida; las flechas irán en línea recta desde la salida.\n";
            }

            Transform caminos = raiz.transform.Find("Caminos");
            if (caminos == null)
            {
                caminos = S.Grupo("Caminos", raiz.transform).transform;
                Undo.RegisterCreatedObjectUndo(caminos.gameObject, "Caminos");
            }
            Transform viejo = caminos.Find("Camino 0");
            if (viejo != null) Undo.DestroyObjectImmediate(viejo.gameObject);
            GameObject tramo = S.Grupo("Camino 0", caminos);
            Undo.RegisterCreatedObjectUndo(tramo, "Camino 0");

            var puntos = new List<Vector3> { interior, afuera };
            puntos.AddRange(medio);
            var lista = new List<Transform>();
            for (int k = 0; k < puntos.Count; k++)
            {
                GameObject p = S.Grupo(k == 0 ? "Interior casa" : k == 1 ? "Salida casa" : $"Punto {k - 1}", tramo.transform);
                p.transform.position = puntos[k];
                lista.Add(p.transform);
            }
            Undo.RecordObject(est0, "Camino a la bienvenida");
            est0.caminoDesdeAnterior = lista.ToArray();
            EditorUtility.SetDirty(est0);

            float distancia = UtilRecorrido.DistanciaPlana(centro, est0.transform.position);
            if (distancia <= est0.radioLlegada)
                avisos += "• La casa está dentro del radio de la Bienvenida: Axo empezará la explicación en cuanto inicie.\n";
        }
        finally
        {
            S.QuitarCollidersTemporales(temporales);
        }

        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorUtility.DisplayDialog("Vecindario VR",
            $"Listo: el jugador ahora empieza dentro de {nombreCasa}, mirando hacia adentro, y las flechas lo llevan " +
            "desde la salida hasta la mesa de Bienvenida." +
            (string.IsNullOrEmpty(avisos) ? "" : "\n\nAVISOS:\n" + avisos) +
            "\n\nGuarda la escena (Ctrl+S) y presiona Play.", "OK");
    }
}
