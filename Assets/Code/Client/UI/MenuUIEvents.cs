using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UIElements;

namespace NavalMOBA.Client
{
    public class MenuUIEvents : MonoBehaviour
    {
        public UnityEvent onButtonClicked, onButtonHover;

        private Button _button;

        void OnEnable() {
            
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            
            _button = root.Q<Button>("PlayGameButton");
            
            // on click
            
            
            // on hover
        }

        public void OnButtonClicked() {
            Debug.Log("Pressed Button");
            onButtonClicked?.Invoke();
        }

        public void OnButtonHover() {
            Debug.Log("Button Hovered");
            onButtonHover?.Invoke();
        }
    }
}
