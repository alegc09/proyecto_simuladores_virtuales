using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using S = VecindarioVRSetup;

/// <summary>
/// Menú "Vecindario VR > Corregir zona de prácticas y estación 1": aplica a la escena ya armada
/// (sin reconstruir nada más) los mismos ajustes que ahora hacen los menús 2 y 3:
///   • Zona de prácticas: etiquetas sin números ("2.1", "2.2"…) y sin encimarse.
///   • Se quita el teletransporte (plataforma verde, plataforma "Destino" y su letrero).
///     La estación 1 se alcanza caminando: se recalculan sus flechas.
///   • Estación 1: los botes de colores giran para que el jugador vea su texto impreso.
/// Se puede ejecutar varias veces sin problema.
/// </summary>
public static class VecindarioCorrecciones
{
    private const float K = S.Escala;
    private static readonly Regex NumeroInicial = new Regex(@"^\s*\d+(\.\d+)*\.?\s+");

    [MenuItem(S.Menu + "Corregir zona de prácticas y estación 1", priority = 30)]
    public static void Corregir()
    {
        GameObject zona = S.BuscarPorNombre(S.NombreZona);
        if (zona == null)
        {
            EditorUtility.DisplayDialog("Vecindario VR", $"No encontré '{S.NombreZona}' en la escena abierta.", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Corregir zona de prácticas y estación 1");
        int grupo = Undo.GetCurrentGroup();
        var hecho = new List<string>();
        var avisos = new List<string>();
        Transform zt = zona.transform;

        // ---------------- 1. Etiquetas de la zona de prácticas ----------------
        int sinNumero = 0;
        foreach (TextMeshPro tmp in zt.GetComponentsInChildren<TextMeshPro>(true))
        {
            string nuevo = NumeroInicial.Replace(tmp.text, "");
            if (nuevo == tmp.text) continue;
            Undo.RecordObject(tmp, "Quitar número");
            tmp.text = nuevo;
            EditorUtility.SetDirty(tmp);
            sinNumero++;
        }
        if (sinNumero > 0) hecho.Add($"Se quitaron los números de {sinNumero} etiqueta(s) de la zona de prácticas.");

        // Separar lata, pelota y bolsa sobre la mesa y acomodar sus etiquetas para que no se encimen.
        Transform mesa = zt.Find("Mesa");
        float topeMesa = mesa != null ? S.Limites(mesa.gameObject).max.y : zt.position.y + 0.85f * K;
        Transform g21 = zt.Find("Grab Actividad 2 1");
        Transform g22 = zt.Find("Throw Actividad 2 2");
        Transform g23 = zt.Find("Joint Actividad 2 3");
        Transform g24 = zt.Find("PushButton Actividad 2 4");

        MoverEnX(zt, g21 != null ? g21.Find("Lata") : null, S.XLata);
        MoverEnX(zt, g22 != null ? g22.Find("Pelota") : null, S.XPelota);
        MoverEnX(zt, g23 != null ? g23.Find("Bolsa de basura") : null, S.XBolsa);

        AjustarEtiqueta(g21, Arriba(zt, S.XLata, topeMesa), S.AnchoEtiquetaMesa);
        AjustarEtiqueta(g22, Arriba(zt, S.XPelota, topeMesa), S.AnchoEtiquetaMesa);
        AjustarEtiqueta(g23, null, S.AnchoEtiquetaSocket);
        AjustarEtiqueta(g24, null, S.AnchoEtiquetaBoton);
        hecho.Add("Se separaron la lata, la pelota y la bolsa, y sus etiquetas ya no se enciman.");

        // ---------------- 2. Quitar el teletransporte ----------------
        int quitados = 0;
        foreach (VRPlatformTeleporter tp in Object.FindObjectsByType<VRPlatformTeleporter>(FindObjectsInactive.Include,
                     FindObjectsSortMode.None))
        {
            // Sólo el de la zona de prácticas (el eco-bus usa su propio componente).
            if (tp == null || !tp.transform.IsChildOf(zt)) continue;
            Transform grupoTp = tp.transform.parent != null && tp.transform.parent != zt ? tp.transform.parent : tp.transform;
            Undo.DestroyObjectImmediate(grupoTp.gameObject);
            quitados++;
        }
        for (GameObject d = S.BuscarPorNombre("Teleport Destino"); d != null; d = S.BuscarPorNombre("Teleport Destino"))
        {
            Undo.DestroyObjectImmediate(d);
            quitados++;
        }
        if (quitados > 0) hecho.Add("Se quitó el teletransporte (plataforma verde y plataforma \"Destino\").");

        // ---------------- 3. Estación 1 ----------------
        Estacion est0 = null, est1 = null;
        foreach (Estacion e in Object.FindObjectsByType<Estacion>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (e.numero == 0) est0 = e;
            else if (e.numero == 1) est1 = e;
        }

        if (est1 == null)
        {
            avisos.Add("No encontré la estación 1 (¿falta el menú 3?).");
        }
        else
        {
            // Flechas: ahora se llega caminando desde la bienvenida.
            if (est0 != null && est1.transform.parent != null)
            {
                bool ok = VecindarioRecorridoSetup.RetrazarCamino(est1.transform.parent, zt, est0, est1);
                hecho.Add("Se recalcularon las flechas de la bienvenida a la estación 1.");
                if (!ok) avisos.Add("No encontré un camino libre hacia la estación 1; sus flechas irán en línea recta.");
            }

            // Botes de colores: el texto impreso debe quedar del lado del jugador.
            Transform act = est1.transform.Find("Actividad - Separar residuos");
            int girados = 0;
            if (act != null)
            {
                Quaternion correcto = est1.transform.rotation * VecindarioRecorridoSetup.GiroBote;
                foreach (Transform hijo in act)
                {
                    if (!hijo.name.StartsWith("Bote ")) continue;
                    if (Quaternion.Angle(hijo.rotation, correcto) < 1f) continue; // ya estaba corregido
                    Undo.RecordObject(hijo, "Girar bote");
                    Vector3 centro = S.Limites(hijo.gameObject).center;
                    hijo.RotateAround(centro, Vector3.up, Mathf.DeltaAngle(hijo.eulerAngles.y, correcto.eulerAngles.y));
                    girados++;
                }
            }
            if (girados > 0) hecho.Add($"Se giraron {girados} botes de la estación 1 para que su texto mire al jugador.");
        }

        // Letreros: refrescar el título (la bienvenida ya no lleva "0.").
        GuionAxo.Cargar(true);
        foreach (Letrero l in Object.FindObjectsByType<Letrero>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (l.titulo != null) Undo.RecordObject(l.titulo, "Refrescar letrero");
            if (l.cuerpo != null) Undo.RecordObject(l.cuerpo, "Refrescar letrero");
            l.Refrescar();
        }

        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

        string msg = string.Join("\n", hecho.ConvertAll(h => "• " + h));
        if (avisos.Count > 0) msg += "\n\nAVISO:\n" + string.Join("\n", avisos.ConvertAll(a => "• " + a));
        Debug.Log("[Vecindario VR] Correcciones:\n" + msg);
        EditorUtility.DisplayDialog("Vecindario VR", msg + "\n\nGuarda la escena (Ctrl+S).", "OK");
    }

    private static Vector3 Arriba(Transform zona, float xLocal, float topeMesa)
    {
        Vector3 p = zona.TransformPoint(new Vector3(xLocal, 0f, 0f));
        p.y = topeMesa + S.AltoEtiquetaMesa * K;
        return p;
    }

    /// <summary>Mueve el objeto a lo largo del eje X local de la zona hasta 'xLocal' (conserva altura y fondo).</summary>
    private static void MoverEnX(Transform zona, Transform obj, float xLocal)
    {
        if (obj == null) return;
        Vector3 local = zona.InverseTransformPoint(obj.position);
        float dx = xLocal - local.x;
        if (Mathf.Abs(dx) < 0.001f) return;
        Undo.RecordObject(obj, "Acomodar objeto");
        obj.position += zona.TransformVector(new Vector3(dx, 0f, 0f));
    }

    /// <summary>Limita el ancho de la etiqueta del grupo (tamaño de letra automático) y, si se da, la mueve.</summary>
    private static void AjustarEtiqueta(Transform grupo, Vector3? pos, float ancho)
    {
        if (grupo == null) return;
        Transform t = grupo.Find("Etiqueta");
        TextMeshPro tmp = t != null ? t.GetComponent<TextMeshPro>() : null;
        if (tmp == null) return;

        Undo.RecordObject(t, "Acomodar etiqueta");
        Undo.RecordObject(tmp, "Acomodar etiqueta");
        if (pos.HasValue) t.position = pos.Value;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMax = 2.0f;
        tmp.fontSizeMin = 0.8f;
        tmp.rectTransform.sizeDelta = new Vector2(ancho, 0.6f);
        EditorUtility.SetDirty(tmp);
    }
}
