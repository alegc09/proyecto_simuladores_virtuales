using UnityEngine;

/// <summary>Utilidades compartidas por el recorrido: altura del suelo, posición del jugador y mallas.</summary>
public static class UtilRecorrido
{
    /// <summary>Posición de la cabeza del jugador (cámara principal), o null si no hay cámara.</summary>
    public static bool PosicionJugador(out Vector3 pos)
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            pos = Vector3.zero;
            return false;
        }
        pos = cam.transform.position;
        return true;
    }

    public static float DistanciaPlana(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    /// <summary>Altura del suelo: terreno, o una calle/acera que esté ligeramente por encima.</summary>
    public static float Suelo(Vector3 p)
    {
        float alto = float.NegativeInfinity;
        foreach (Terrain t in Terrain.activeTerrains)
        {
            Vector3 tp = t.transform.position;
            Vector3 tam = t.terrainData.size;
            if (p.x >= tp.x && p.x <= tp.x + tam.x && p.z >= tp.z && p.z <= tp.z + tam.z)
                alto = Mathf.Max(alto, t.SampleHeight(p) + tp.y);
        }

        if (Physics.Raycast(new Vector3(p.x, p.y + 50f, p.z), Vector3.down, out RaycastHit hit, 200f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            bool esJugador = hit.collider.GetComponentInParent<CharacterController>() != null;
            if (!esJugador && (float.IsNegativeInfinity(alto) || (hit.point.y >= alto - 0.05f && hit.point.y - alto < 0.6f)))
                alto = hit.point.y;
        }

        return float.IsNegativeInfinity(alto) ? p.y : alto;
    }

    /// <summary>
    /// Flecha plana de doble cara en el plano XZ, apuntando a +Z, centrada en el origen.
    /// Largo 1 (de z = -0.5 a z = 0.5) y ancho 0.7.
    /// </summary>
    public static Mesh MallaFlecha()
    {
        Vector3[] contorno =
        {
            new Vector3(-0.14f, 0f, -0.5f), new Vector3(0.14f, 0f, -0.5f),
            new Vector3(0.14f, 0f, 0.05f), new Vector3(0.35f, 0f, 0.05f),
            new Vector3(0f, 0f, 0.5f),
            new Vector3(-0.35f, 0f, 0.05f), new Vector3(-0.14f, 0f, 0.05f)
        };
        // Triángulos de la cara superior (normal +Y).
        int[] arriba = { 0, 6, 1, 1, 6, 2, 5, 4, 3 };

        var vertices = new Vector3[contorno.Length * 2];
        var normales = new Vector3[contorno.Length * 2];
        for (int i = 0; i < contorno.Length; i++)
        {
            vertices[i] = contorno[i];
            normales[i] = Vector3.up;
            vertices[i + contorno.Length] = contorno[i];
            normales[i + contorno.Length] = Vector3.down;
        }

        var tris = new int[arriba.Length * 2];
        for (int i = 0; i < arriba.Length; i += 3)
        {
            tris[i] = arriba[i];
            tris[i + 1] = arriba[i + 1];
            tris[i + 2] = arriba[i + 2];
            // Cara inferior con el orden invertido.
            tris[arriba.Length + i] = arriba[i] + contorno.Length;
            tris[arriba.Length + i + 1] = arriba[i + 2] + contorno.Length;
            tris[arriba.Length + i + 2] = arriba[i + 1] + contorno.Length;
        }

        var m = new Mesh { name = "Flecha" };
        m.vertices = vertices;
        m.normals = normales;
        m.triangles = tris;
        m.RecalculateBounds();
        return m;
    }

    public static GameObject CrearFlecha(string nombre, Transform padre, Material mat, Mesh malla)
    {
        var go = new GameObject(nombre);
        go.transform.SetParent(padre, false);
        go.AddComponent<MeshFilter>().sharedMesh = malla;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }
}
