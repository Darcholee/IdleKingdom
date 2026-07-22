using UnityEngine;

public class UIPanelToggle : MonoBehaviour
{
    [SerializeField] private GameObject panel;

    public void TogglePanel()
    {
        if (panel == null)
        {
            return;
        }

        bool newState = !panel.activeSelf;
        panel.SetActive(newState);
    }

    public void SetPanelState(bool state)
    {
        if (panel == null) return;
        panel.SetActive(state);
    }
}
