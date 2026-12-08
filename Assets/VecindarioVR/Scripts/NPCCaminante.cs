using UnityEngine;

/// <summary>
/// NPC que camina en circuito por una lista de puntos (la orilla de las calles), con la animación
/// de caminar "en su lugar" de Mixamo. El avance lo hace este script, no la animación (sin Root Motion).
/// La altura de cada punto ya viene calculada (suelo o calle), así que no hace raycasts en cada cuadro.
/// Lo crea el menú "Vecindario VR > 7. NPCs caminando por el vecindario".
/// </summary>
public class NPCCaminante : MonoBehaviour
{
    [Tooltip("Puntos del circuito (posiciones del mundo, ya a la altura del suelo). Al final regresa al primero.")]
    public Vector3[] puntos;

    [Tooltip("Velocidad (m del mundo por segundo). El vecindario está a escala ×5: 1.3 m/s humanos ≈ 6.5.")]
    public float velocidad = 6.5f;

    [Tooltip("Qué tan rápido gira hacia la siguiente dirección.")]
    public float velocidadGiro = 4f;

    [Tooltip("Punto del circuito donde empieza.")]
    public int indiceInicial;

    [Tooltip("Velocidad con la que la animación se ve natural (para ajustar el paso a la velocidad real).")]
    public float velocidadAnimacion = 6.5f;

    [Tooltip("Distancia (m del mundo) que guarda con los vehículos en movimiento (eco-bus, camión).")]
    public float margenVehiculos = 5f;

    private int siguiente;
    private Animator animator;
    private Vector3 posCamino; // dónde va en el circuito (sin el desvío para esquivar vehículos)
    private Vector3 esquiva;

    private void Start()
    {
        animator = GetComponentInChildren<Animator>();
        if (animator != null)
        {
            animator.applyRootMotion = false;
            if (velocidadAnimacion > 0.01f) animator.speed = velocidad / velocidadAnimacion;
        }
        if (puntos == null || puntos.Length < 2)
        {
            enabled = false;
            return;
        }
        int i0 = ((indiceInicial % puntos.Length) + puntos.Length) % puntos.Length;
        transform.position = puntos[i0];
        posCamino = puntos[i0];
        siguiente = (i0 + 1) % puntos.Length;
        Vector3 dir = Plano(puntos[siguiente] - puntos[i0]);
        if (dir != Vector3.zero) transform.rotation = Quaternion.LookRotation(dir);
    }

    private void Update()
    {
        float avance = velocidad * Time.deltaTime;
        Vector3 pos = posCamino;

        // Avanzar (puede pasar por varios puntos en un cuadro si están muy juntos).
        for (int vueltas = 0; avance > 0f && vueltas <= puntos.Length; vueltas++)
        {
            Vector3 objetivo = puntos[siguiente];
            Vector3 delta = objetivo - pos;
            float distPlana = new Vector2(delta.x, delta.z).magnitude;
            if (distPlana <= avance)
            {
                pos = objetivo;
                avance -= distPlana;
                siguiente = (siguiente + 1) % puntos.Length;
            }
            else
            {
                pos += delta * (avance / distPlana); // incluye la altura: sube y baja con el terreno
                avance = 0f;
            }
        }
        posCamino = pos;

        // Hacerse a un lado si viene el eco-bus o el camión.
        Vector3 apartarse = EsquivarVehiculos.Empuje(pos, margenVehiculos, 12f * margenVehiculos);
        esquiva = Vector3.MoveTowards(esquiva, apartarse, Mathf.Max(velocidad * 4f, 20f) * Time.deltaTime);
        transform.position = pos + esquiva;

        Vector3 hacia = Plano(puntos[siguiente] - pos);
        if (hacia != Vector3.zero)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(hacia),
                velocidadGiro * Time.deltaTime);
    }

    private static Vector3 Plano(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude < 0.0001f ? Vector3.zero : v.normalized;
    }

    private void OnDrawGizmosSelected()
    {
        if (puntos == null || puntos.Length < 2) return;
        Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.8f);
        for (int i = 0; i < puntos.Length; i++)
            Gizmos.DrawLine(puntos[i] + Vector3.up, puntos[(i + 1) % puntos.Length] + Vector3.up);
    }
}
