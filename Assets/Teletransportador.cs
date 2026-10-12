using UnityEngine;

public class Teletransportador : MonoBehaviour
{
    [Header("Configuración")]
    public Transform jugador; /* Arrastra aquí a tu personaje*/
    public Transform destino; /* Arrastra aquí un objeto vacío que indique la posición destino*/

    public void Teletransportar()
    {
        if (jugador != null && destino != null)
        {
            /*Cambiamos la posición del jugador a la posición del destino*/
            jugador.position = destino.position;
            
            /*Opcional: si usas CharacterController, debes desactivarlo antes de moverlo*/
            /*para evitar errores de colisión.*/
        }
    }
}