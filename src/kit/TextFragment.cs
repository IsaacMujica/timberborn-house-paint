using Timberborn.BaseComponentSystem;
using Timberborn.CoreUI;
using Timberborn.EntityPanelSystem;
using UnityEngine;
using UnityEngine.UIElements;

namespace BuildingKit
{
    /// <summary>A green box in the window of a selected building that shows some text about one component of the mod. The game asks every
    /// frame; this asks for the text twice a second and only touches the label when it changed. Needs PanelStyle.cs.</summary>
    public abstract class TextFragment<T> : IEntityPanelFragment where T : BaseComponent
    {
        private const float SecondsBetweenUpdates = .5f;
        private Label _text;
        private T _subject;
        private float _nextUpdate;

        protected VisualElement Root { get; private set; }

        public VisualElement InitializeFragment()
        {
            Root = PanelStyle.Box();
            _text = PanelStyle.Text();
            Root.Add(_text);
            AddContent(Root);
            return Root;
        }

        public void ShowFragment(BaseComponent entity)
        {
            _subject = entity.GetComponent<T>();
            UpdateNow();
        }

        public void ClearFragment()
        {
            _subject = null;
            Root.ToggleDisplayStyle(false);
        }

        public void UpdateFragment()
        {
            var visible = _subject && IsVisible(_subject);
            Root.ToggleDisplayStyle(visible);
            if (!visible || Time.unscaledTime < _nextUpdate) return;
            _nextUpdate = Time.unscaledTime + SecondsBetweenUpdates;
            var text = GetText(_subject);
            if (text != _text.text) _text.text = text;
            _text.ToggleDisplayStyle(!string.IsNullOrEmpty(text));
        }

        /// <summary>For a button of the mod: shows at once what the click changed.</summary>
        protected void UpdateNow()
        {
            _nextUpdate = 0f;
            UpdateFragment();
        }

        /// <summary>The selected building, or null.</summary>
        protected T Subject => _subject ? _subject : null;

        /// <summary>By default, components that switch themselves off until the building is finished show nothing before that.</summary>
        protected virtual bool IsVisible(T subject) => subject.Enabled;

        /// <summary>Buttons and other things below the text.</summary>
        protected virtual void AddContent(VisualElement root)
        {
        }

        protected abstract string GetText(T subject);
    }
}
