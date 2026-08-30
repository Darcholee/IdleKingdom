using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

public class UIPanelCloseHandler : MonoBehaviour
{
    [Header("Settings")]
    [SerializeField] private bool enableDebugLogs = false;

    private void Update()
    {
        // Android back button using new Input System
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (enableDebugLogs) Debug.Log("[UIPanelCloseHandler] Back button pressed");
            CloseClosablePanel();
        }
    }

    private void CloseClosablePanel()
    {
        // 1. Settings panel
        GameObject settingsPanel = GameObject.Find("SettingsPanel");
        if (settingsPanel != null && settingsPanel.activeSelf)
        {
            if (enableDebugLogs) Debug.Log("Closing Settings panel");
            settingsPanel.SetActive(false);
            return;
        }

        // 2. Blacksmith panel
        if (GameManager.Instance != null && GameManager.Instance.IsBlacksmithUIActive())
        {
            if (enableDebugLogs) Debug.Log("Closing Blacksmith panel");
            GameManager.Instance.ToggleBlackSmithUI();
            return;
        }

        // 3. Market panel
        if (GameManager.Instance != null && GameManager.Instance.IsMarketUIActive())
        {
            if (enableDebugLogs) Debug.Log("Closing Market panel");
            GameManager.Instance.ToggleMarketUI();
            return;
        }

        // 4. Help panel
        // --- FIX: Replace FindFirstObjectByType with FindAnyObjectByType ---
        HelpPanelManager help = FindAnyObjectByType<HelpPanelManager>();
        if (help != null && help.gameObject.activeSelf)
        {
            if (enableDebugLogs) Debug.Log("Closing Help panel");
            help.gameObject.SetActive(false);
            return;
        }

        if (enableDebugLogs) Debug.Log("No closable panel found");
    }
}