using UnityEngine;

public class SeguidorRuta : MonoBehaviour
{
    [Header("Configuración de Ruta")]
    public Transform[] puntosRuta; // Aquí arrastrarás tus puntos en el Inspector
    public float velocidad = 5.0f;
    public float velocidadGiro = 5.0f;
    public float distanciaTolerancia = 0.5f;

    private int indiceActual = 0;

    void Update()
    {
        // Si no hay puntos definidos, no hace nada
        if (puntosRuta.Length == 0) return;

        // Obtener la posición del punto objetivo actual
        Vector3 posicionObjetivo = puntosRuta[indiceActual].position;

        // Opcional: Ignorar la diferencia de altura (Y) para que el camión no se incline hacia arriba/abajo drásticamente
        posicionObjetivo.y = transform.position.y;

        // 1. Calcular dirección hacia el objetivo
        Vector3 direccion = posicionObjetivo - transform.position;

        // 2. Mover el camión hacia el punto objetivo
        transform.position = Vector3.MoveTowards(transform.position, posicionObjetivo, velocidad * Time.deltaTime);

        // 3. Rotar suavemente el camión hacia la dirección del movimiento
        if (direccion != Vector3.zero)
        {
            Quaternion rotacionObjetivo = Quaternion.LookRotation(direccion);
            transform.rotation = Quaternion.Slerp(transform.rotation, rotacionObjetivo, velocidadGiro * Time.deltaTime);
        }

        // 4. Verificar si el camión ya llegó al punto actual
        if (Vector3.Distance(transform.position, posicionObjetivo) < distanciaTolerancia)
        {
            // Pasar al siguiente punto
            indiceActual++;

            // Si llegó al final de la ruta, reiniciar al primer punto (bucle)
            if (indiceActual >= puntosRuta.Length)
            {
                indiceActual = 0;
            }
        }
    }
}