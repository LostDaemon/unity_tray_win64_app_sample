using UnityEngine;
using UnityEngine.UIElements;

namespace Game.UI
{
    public sealed class WidgetWindow : MonoBehaviour
    {
        void Awake()
        {
            var document = gameObject.AddComponent<UIDocument>();
            document.panelSettings = CreatePanelSettings();
            document.visualTreeAsset = Resources.Load<VisualTreeAsset>("UI/WidgetWindow");
        }

        static PanelSettings CreatePanelSettings()
        {
            var settings = ScriptableObject.CreateInstance<PanelSettings>();
            settings.scaleMode = PanelScaleMode.ConstantPixelSize;
            return settings;
        }
    }
}
