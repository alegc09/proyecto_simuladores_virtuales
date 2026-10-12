using UnityEngine;

public class Boton3D : MonoBehaviour
{
    [Header("Referencias")]
    public Transform jugador;
    public Transform destino;

    private void OnMouseDown()
    {
        if (jugador != null && destino != null)
        {
            // Intentamos obtener el CharacterController si existe
            CharacterController cc = jugador.GetComponent<CharacterController>();

            if (cc != null)
            {
                // Desactivamos el controlador para permitir el teletransporte
                cc.enabled = false;
                
                // Teletransporte usando coordenadas globales (World Space)
                jugador.position = destino.position;
                jugador.rotation = destino.rotation;
                
                // Reactivamos el controlador
                cc.enabled = true;
            }
            else
            {
                // Si no tiene CharacterController, movemos directamente
                jugador.position = destino.position;
                jugador.rotation = destino.rotation;
            }

            Debug.Log("Teletransporte completado a: " + destino.position);
        }
        else
        {
            Debug.LogError("Faltan asignar el Jugador o el Destino en el script.");
        }
    }
}