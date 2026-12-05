using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace NavalMOBA.Common
{
    [RequireComponent(typeof(PanelRenderer))]
    public class MenuSceneController : MonoBehaviour
    {

        [Serializable]
        public struct SceneButtonBinding
        {
            [Tooltip("The exact 'Name' of the Button being clicked.")]
            public string buttonName;

            [Tooltip("The exact name of the scene being loaded.")]
            public string sceneName;
        }

        [Header("Scene Navigation Buttons")] [SerializeField]
        private List<SceneButtonBinding> sceneButtons = new();

        [Header("Utility Buttons")] [SerializeField]
        private string exitButtonName = "ExitButton";

        private PanelRenderer panelRenderer;
        private Button exitButton;

        private readonly Dictionary<Button, Action> registeredCallbacks = new();

        private void Awake() {
            panelRenderer = GetComponent<PanelRenderer>();
        }

        private void OnEnable() {
            // PanelRenderer has no reliable rootVisualElement property.
            // The callback fires immediately if the UI is already built,
            // and again whenever the tree is rebuilt (e.g. UXML live reload).
            panelRenderer.RegisterUIReloadCallback(OnUIReload);
        }

        private void OnDisable() {
            panelRenderer.UnregisterUIReloadCallback(OnUIReload);
            UnbindButtons();
        }

        private void OnUIReload(PanelRenderer _renderer, VisualElement _root, int _version) {
            // A rebuild creates new Button instances. Drop handlers on the old ones first.
            UnbindButtons();
            BindButtons(_root);
        }

        private void BindButtons(VisualElement _root) {
            foreach (SceneButtonBinding _binding in sceneButtons) {
                Button _button = _root.Q<Button>(_binding.buttonName);

                if (_button != null) {
                    // Capture the sceneName in a local var for the lambda
                    string _targetScene = _binding.sceneName;
                    Action _loadAction = () => SceneManager.LoadScene(_targetScene);

                    _button.clicked += _loadAction;
                    registeredCallbacks[_button] = _loadAction;
                }
                else {
                    Debug.LogWarning($"[MenuSceneController] Button '{_binding.buttonName}' not found.");
                }
            }

            if (!string.IsNullOrEmpty(exitButtonName)) {
                exitButton = _root.Q<Button>(exitButtonName);

                if (exitButton != null) {
                    exitButton.clicked += ExitGame;
                }
                else {
                    Debug.LogWarning($"[MenuSceneController] Exit button '{exitButtonName}' not found.");
                }
            }
        }

        private void UnbindButtons() {
            foreach (var _pair in registeredCallbacks) {
                if (_pair.Key != null) {
                    _pair.Key.clicked -= _pair.Value;
                }
            }
            registeredCallbacks.Clear();

            if (exitButton != null) {
                exitButton.clicked -= ExitGame;
                exitButton = null;
            }
        }

        private void ExitGame() {
            Application.Quit();

            #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
            #endif
        }
    }
}
