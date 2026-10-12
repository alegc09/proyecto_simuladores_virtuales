using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class JugadorAjolote : MonoBehaviour
{
    [Header("Configuraci�n de Movimiento")]
    public float velocidad = 5.0f;
    public float gravedad = -9.81f;

    [Header("Configuraci�n de C�mara")]
    public Transform camaraJugador; // Aqu� arrastraremos la c�mara
    public float sensibilidadRaton = 150f;

    private CharacterController controller;
    private Vector3 velocidadCaida;
    private float rotacionX = 0f;

    void Start()
    {
        controller = GetComponent<CharacterController>();

        // Oculta y bloquea el cursor del rat�n en el centro de la pantalla
        Cursor.lockState = CursorLockMode.Locked;
    }

    void Update()
    {
        // ==========================================
        // 1. ROTACI�N DE LA C�MARA (VISTA CON RAT�N)
        // ==========================================
        float ratonX = Input.GetAxis("Mouse X") * sensibilidadRaton * Time.deltaTime;
        float ratonY = Input.GetAxis("Mouse Y") * sensibilidadRaton * Time.deltaTime;

        // Rotaci�n vertical (mirar arriba/abajo) aplicada a la c�mara
        rotacionX -= ratonY;
        rotacionX = Mathf.Clamp(rotacionX, -90f, 90f); // Evita que la cabeza d� una vuelta de 360 grados
        camaraJugador.localRotation = Quaternion.Euler(rotacionX, 0f, 0f);

        // Rotaci�n horizontal (mirar a los lados) aplicada a todo el cuerpo del ajolote
        transform.Rotate(Vector3.up * ratonX);

        // ==========================================
        // 2. MOVIMIENTO (TECLAS WASD O FLECHAS)
        // ==========================================
        float x = Input.GetAxis("Horizontal"); // A, D, Izquierda, Derecha
        float z = Input.GetAxis("Vertical");   // W, S, Arriba, Abajo

        // Calcular direcci�n basada en hacia d�nde est� mirando el jugador
        Vector3 mover = transform.right * x + transform.forward * z;
        controller.Move(mover * velocidad * Time.deltaTime);

        // ==========================================
        // 3. GRAVEDAD B�SICA
        // ==========================================
        if (controller.isGrounded && velocidadCaida.y < 0)
        {
            // Mantiene al jugador pegado al suelo si ya lo toc�
            velocidadCaida.y = -2f;
        }
        velocidadCaida.y += gravedad * Time.deltaTime;
        controller.Move(velocidadCaida * Time.deltaTime);
    }
    
}