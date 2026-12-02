using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

/// <summary>
/// Actividad 3 · Teletransporte entre plataformas.
/// Cuando el jugador (con el Tag indicado) entra en la plataforma de entrada,
/// se le traslada al punto de destino (posición y orientación).
/// Funciona con el XR Origin (usa el Teleportation Provider) y también con un
/// jugador de escritorio que tenga CharacterController.
/// </summary>
[RequireComponent(typeof(Collider))]
public class VRPlatformTeleporter : MonoBehaviour
{
    [Header("Referencias de Destino")]
    [Tooltip("Punto exacto (posición y orientación) donde aparecerá el jugador.")]
    public Transform destinationPoint;

    [Header("Filtro de Detección")]
    [Tooltip("Tag que debe tener el jugador (el XR Origin) para activar el teletransporte.")]
    public string playerTag = "Player";

    [Header("Opciones")]
    [Tooltip("Además del trigger, detecta cuando la cámara del XR Origin está sobre la plataforma. " +
             "Útil con el simulador o si el XR Origin no tiene collider.")]
    public bool detectarPorCamara = true;

    [Tooltip("Segundos mínimos entre dos teletransportes seguidos.")]
    public float tiempoEspera = 1.0f;

    [Tooltip("Si se asigna, solo funciona cuando esa estación del recorrido está activa o completada.")]
    public Estacion requiereEstacion;

    [Tooltip("Se invoca después de teletransportar al jugador.")]
    public UnityEvent alTeletransportar = new UnityEvent();

    private Collider zona;
    private XROrigin origin;
    private bool camaraDentro;
    private float ultimoTeletransporte = -999f;

    private void Awake()
    {
        zona = GetComponent<Collider>();
        zona.isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        Transform jugador = BuscarJugador(other.transform);
        if (jugador != null)
        {
            Teletransportar(jugador);
        }
    }

    private void Update()
    {
        if (!detectarPorCamara) return;

        if (origin == null)
        {
            origin = FindAnyObjectByType<XROrigin>();
            if (origin == null) return;
        }

        if (!origin.isActiveAndEnabled || origin.Camera == null || !origin.CompareTag(playerTag))
        {
            camaraDentro = false;
            return;
        }

        Vector3 p = origin.Camera.transform.position;
        Bounds b = zona.bounds;
        bool dentro = p.x >= b.min.x && p.x <= b.max.x &&
                      p.z >= b.min.z && p.z <= b.max.z &&
                      p.y >= b.min.y - 0.5f && p.y <= b.max.y + 3f;

        if (dentro && !camaraDentro)
        {
            Teletransportar(origin.transform);
        }
        camaraDentro = dentro;
    }

    private Transform BuscarJugador(Transform t)
    {
        XROrigin xr = t.GetComponentInParent<XROrigin>();
        if (xr != null && xr.CompareTag(playerTag)) return xr.transform;

        for (Transform p = t; p != null; p = p.parent)
        {
            if (p.CompareTag(playerTag)) return p;
        }
        return null;
    }

    public void Teletransportar(Transform jugador)
    {
        if (destinationPoint == null)
        {
            Debug.LogWarning($"[{name}] No hay Destination Point asignado en VRPlatformTeleporter.");
            return;
        }

        if (Time.time - ultimoTeletransporte < tiempoEspera) return;
        if (requiereEstacion != null && requiereEstacion.Estado == EstadoEstacion.Bloqueada) return;
        ultimoTeletransporte = Time.time;

        XROrigin xr = jugador.GetComponent<XROrigin>();
        if (xr != null)
        {
            TeleportationProvider provider = xr.GetComponentInChildren<TeleportationProvider>();
            bool encolado = false;

            if (provider != null && provider.isActiveAndEnabled)
            {
                encolado = provider.QueueTeleportRequest(new TeleportRequest
                {
                    destinationPosition = destinationPoint.position,
                    destinationRotation = destinationPoint.rotation,
                    matchOrientation = MatchOrientation.TargetUpAndForward
                });
            }

            if (!encolado)
            {
                // Respaldo: mover el XR Origin directamente.
                CharacterController cc = xr.GetComponent<CharacterController>();
                bool ccActivo = cc != null && cc.enabled;
                if (ccActivo) cc.enabled = false;

                xr.MatchOriginUpCameraForward(destinationPoint.up, destinationPoint.forward);
                xr.MoveCameraToWorldLocation(destinationPoint.position + destinationPoint.up * xr.CameraInOriginSpaceHeight);

                if (ccActivo) cc.enabled = true;
            }
        }
        else
        {
            // Jugador de escritorio (por ejemplo, el ajolote con CharacterController).
            CharacterController cc = jugador.GetComponent<CharacterController>();
            bool ccActivo = cc != null && cc.enabled;
            if (ccActivo) cc.enabled = false;

            jugador.SetPositionAndRotation(destinationPoint.position,
                Quaternion.Euler(0f, destinationPoint.eulerAngles.y, 0f));

            if (ccActivo) cc.enabled = true;
        }

        Debug.Log($"[{name}] Teletransporte a {destinationPoint.name} ({destinationPoint.position}).");
        alTeletransportar.Invoke();
    }

    private void OnDrawGizmos()
    {
        if (destinationPoint == null) return;
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(transform.position + Vector3.up * 0.2f, destinationPoint.position + Vector3.up * 0.2f);
        Gizmos.DrawWireSphere(destinationPoint.position, 0.3f);
        Gizmos.DrawRay(destinationPoint.position + Vector3.up * 0.2f, destinationPoint.forward);
    }
}
