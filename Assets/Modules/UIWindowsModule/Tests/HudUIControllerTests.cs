using DG.Tweening;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UIWindows.Tests
{
    public sealed class HudUIControllerTests
    {
        private GameObject _hudRoot;
        private GameObject _windowRoot;
        private HudUIController _hud;
        private TestWindow _window;
        private CanvasGroup _windowContent;

        [SetUp]
        public void SetUp()
        {
            _windowRoot = new GameObject("Window");
            GameObject content = new GameObject("Content");
            content.transform.SetParent(_windowRoot.transform);
            _windowContent = content.AddComponent<CanvasGroup>();
            _window = _windowRoot.AddComponent<TestWindow>();
            SetContent(_window, _windowContent);
            _window.HideImmediately();

            _hudRoot = new GameObject("HudUI");
            GameObject hudContent = new GameObject("Container");
            hudContent.transform.SetParent(_hudRoot.transform);
            _hud = _hudRoot.AddComponent<HudUIController>();
            SetContent(_hud, hudContent.AddComponent<CanvasGroup>());
        }

        [TearDown]
        public void TearDown()
        {
            DOTween.KillAll();
            Object.DestroyImmediate(_hudRoot);
            Object.DestroyImmediate(_windowRoot);
        }

        [Test]
        public void TapOnARegisteredButton_ShowsItsWindow()
        {
            HudButton button = AddButton(_window);
            _hud.Register(button);

            button.Button.onClick.Invoke();

            Assert.IsTrue(_window.IsShown);
        }

        [Test]
        public void Register_Twice_AddsTheButtonOnce()
        {
            HudButton button = AddButton(_window);

            _hud.Register(button);
            _hud.Register(button);

            Assert.AreEqual(1, _hud.Buttons.Count);
        }

        [Test]
        public void Register_ButtonWithoutWindow_IsRefused()
        {
            HudButton button = AddButton(null);

            UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("opens no window"));
            _hud.Register(button);

            Assert.AreEqual(0, _hud.Buttons.Count);
        }

        [Test]
        public void SetButtonsShown_False_HidesTheButtonsOfThatWindowOnly()
        {
            HudButton button = AddButton(_window);
            HudButton other = AddButton(_hud);
            _hud.Register(button);
            _hud.Register(other);

            _hud.SetButtonsShown(_window, false);
            DOTween.CompleteAll();

            Assert.IsFalse(button.gameObject.activeSelf);
            Assert.IsTrue(other.gameObject.activeSelf);
        }

        [Test]
        public void SetButtonsShown_True_BringsTheButtonBack()
        {
            HudButton button = AddButton(_window);
            _hud.Register(button);
            _hud.SetButtonsShown(_window, false);
            DOTween.CompleteAll();

            _hud.SetButtonsShown(_window, true);
            DOTween.CompleteAll();

            CanvasGroup group = button.GetComponent<CanvasGroup>();
            Assert.IsTrue(button.gameObject.activeSelf);
            Assert.AreEqual(1f, group.alpha);
            Assert.IsTrue(group.blocksRaycasts);
        }

        [Test]
        public void SetButtonsShown_False_TakesNoTapsWhileFading()
        {
            HudButton button = AddButton(_window);
            _hud.Register(button);

            _hud.SetButtonsShown(_window, false);

            Assert.IsFalse(button.GetComponent<CanvasGroup>().blocksRaycasts);
        }

        private HudButton AddButton(BaseUIWindow window)
        {
            GameObject go = new GameObject("Button", typeof(RectTransform), typeof(Image), typeof(Button),
                typeof(CanvasGroup));
            go.transform.SetParent(_hudRoot.transform);
            HudButton button = go.AddComponent<HudButton>();
            SerializedObject serialized = new SerializedObject(button);
            serialized.FindProperty("_window").objectReferenceValue = window;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return button;
        }

        private static void SetContent(BaseUIWindow window, CanvasGroup content)
        {
            SerializedObject serialized = new SerializedObject(window);
            serialized.FindProperty("_content").objectReferenceValue = content;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
