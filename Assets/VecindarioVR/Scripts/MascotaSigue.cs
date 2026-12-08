using UnityEngine;

/// <summary>
/// Mascota (el perrito) que camina junto a su dueño: se mantiene a un lado de él, un poco atrás,
/// girando y avanzando suavemente. La velocidad de su animación se ajusta a lo que realmente avanza.
/// Lo crea el menú "Vecindario VR > 8. Agregar NPCs nuevos, casas, perrito y auto".
/// </summary>
public class MascotaSigue : MonoBehaviour
{
    [Tooltip("A quién sigue (el NPC que lo pasea).")]
    public Transform dueno;

    [Tooltip("Posición respecto al dueño, en metros del mundo (x = a su derecha, z = adelante).")]
    public Vector3 desplazamiento = new Vector3(-3f, 0f, -1f);

    [Tooltip("Qué tan rápido alcanza su lugar junto al dueño.")]
    public float suavizado = 3f;

    [Tooltip("Velocidad (m del mundo por segundo) con la que su animación de caminar se ve natural.")]
    public float velocidadAnimacion = 5f;

    private Animator animator;
    private Vector3 anterior;

    private void Start()
    {
        animator = GetComponentInChildren<Animator>();
        if (animator != null) animator.applyRootMotion = false;
        if (dueno == null)
        {
            enabled = false;
            return;
        }
        transform.position = Objetivo();
        transform.rotation = Quaternion.LookRotation(Plano(dueno.forward));
        anterior = transform.position;
    }

    private void Update()
    {
        Vector3 objetivo = Objetivo();
        float rapidez = EsquivarVehiculos.Empuje(transform.position, 5f, 60f) != Vector3.zero ? suavizado * 4f : suavizado;
        Vector3 pos = Vector3.Lerp(transform.position, objetivo, 1f - Mathf.Exp(-rapidez * Time.deltaTime));
        transform.position = pos;

        Vector3 mov = Plano(pos - anterior);
        Vector3 mirar = mov != Vector3.zero ? mov : Plano(dueno.forward);
        if (mirar != Vector3.zero)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(mirar), 5f * Time.deltaTime);

        if (animator != null)
        {
            if (Time.deltaTime > 0f && velocidadAnimacion > 0.01f)
            {
                float v = new Vector2(pos.x - anterior.x, pos.z - anterior.z).magnitude / Time.deltaTime;
                animator.speed = Mathf.Lerp(animator.speed, Mathf.Clamp(v / velocidadAnimacion, 0.3f, 2f), 5f * Time.deltaTime);
            }
            // Por si la animación importada del .glb no viene marcada como bucle.
            AnimatorStateInfo st = animator.GetCurrentAnimatorStateInfo(0);
            if (!st.loop && st.normalizedTime >= 1f) animator.Play(st.fullPathHash, 0, st.normalizedTime % 1f);
        }
        anterior = pos;
    }

    private Vector3 Objetivo()
    {
        Vector3 f = Plano(dueno.forward);
        Vector3 r = new Vector3(f.z, 0f, -f.x);
        Vector3 p = dueno.position + r * desplazamiento.x + f * desplazamiento.z + Vector3.up * desplazamiento.y;
        return p + EsquivarVehiculos.Empuje(p, 5f, 60f); // hacerse a un lado si viene el eco-bus o el camión
    }

    private static Vector3 Plano(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude < 0.0001f ? Vector3.zero : v.normalized;
    }
}
