using UnityEngine;
using UnityEngine.SceneManagement;

public class IrMapa : MonoBehaviour

{
    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.E))
        {
            IrMapita();
        }
    }

    public void IrMapita()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Time.timeScale = 1f;

        SceneManager.LoadScene("Mapita");
    }
}