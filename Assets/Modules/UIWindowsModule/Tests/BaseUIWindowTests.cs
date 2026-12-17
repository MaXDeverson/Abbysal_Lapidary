using DG.Tweening;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.UIWindows.Tests
{
    internal sealed class TestWindow : BaseUIWindow
    {
    }

    public sealed class BaseUIWindowTests
    {
        private GameObject _root;
        private CanvasGroup _content;
        private TestWindow _window;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Window");
            GameObject content = new GameObject("Content");
            content.transform.SetParent(_root.transform);
            _content = content.AddComponent<CanvasGroup>();
            _window = _root.AddComponent<TestWindow>();

            SerializedObject serialized = new SerializedObject(_window);
            serialized.FindProperty("_content").objectReferenceValue = _content;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown()
        {
            DOTween.KillAll();
            Object.DestroyImmediate(_root);
        }

        [Test]
        public void ShowImmediately_SwitchesContentOnAtFullAlpha()
        {
            _window.HideImmediately();

            _window.ShowImmediately();

            AssertShown();
        }

        [Test]
        public void HideImmediately_SwitchesContentOffAtZeroAlpha()
        {
            _window.HideImmediately();

            AssertHidden();
        }

        [Test]
        public void Show_SwitchesContentOnAtOnceAndFadesIn()
        {
            _window.HideImmediately();

            _window.Show();

            Assert.IsTrue(_content.gameObject.activeSelf);
            Assert.AreEqual(0f, _content.alpha);

            DOTween.CompleteAll();

            AssertShown();
        }

        [Test]
        public void Hide_KeepsContentOnUntilTheFadeEnds()
        {
            _window.Hide();

            Assert.IsTrue(_content.gameObject.activeSelf);
            Assert.AreEqual(1f, _content.alpha);

            DOTween.CompleteAll();

            AssertHidden();
        }

        [Test]
        public void Hide_TakesNoTapsWhileFading()
        {
            _window.Hide();

            Assert.IsFalse(_content.blocksRaycasts);
        }

        [Test]
        public void Show_TakesTapsAgainAfterHide()
        {
            _window.Hide();

            _window.Show();

            Assert.IsTrue(_content.blocksRaycasts);
        }

        [Test]
        public void Show_KillsTheHideUnderWay()
        {
            _window.Hide();

            _window.Show();
            DOTween.CompleteAll();

            AssertShown();
        }

        [Test]
        public void Hide_KillsTheShowUnderWay()
        {
            _window.HideImmediately();
            _window.Show();

            _window.Hide();
            DOTween.CompleteAll();

            AssertHidden();
        }

        [Test]
        public void ShowImmediately_KillsTheHideUnderWay()
        {
            _window.Hide();

            _window.ShowImmediately();
            DOTween.CompleteAll();

            AssertShown();
        }

        [Test]
        public void HideImmediately_KillsTheShowUnderWay()
        {
            _window.HideImmediately();
            _window.Show();

            _window.HideImmediately();
            DOTween.CompleteAll();

            AssertHidden();
        }

        private void AssertShown()
        {
            Assert.IsTrue(_content.gameObject.activeSelf);
            Assert.AreEqual(1f, _content.alpha);
        }

        private void AssertHidden()
        {
            Assert.IsFalse(_content.gameObject.activeSelf);
            Assert.AreEqual(0f, _content.alpha);
        }
    }
}
