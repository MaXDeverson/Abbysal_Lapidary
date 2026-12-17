using DG.Tweening;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UIWindows.Tests
{
    internal sealed class OverlayClickCountingWindow : BaseUIWindow
    {
        public int OverlayClicks;

        protected override void OnBackOverlayClicked()
        {
            OverlayClicks++;
        }
    }

    public sealed class BackOverlayTests
    {
        private GameObject _root;
        private CanvasGroup _content;
        private BackOverlay _overlay;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Window");

            GameObject overlay = new GameObject("BackOverlay", typeof(RectTransform), typeof(Image), typeof(Button),
                typeof(CanvasGroup), typeof(BackOverlay));
            overlay.transform.SetParent(_root.transform);
            _overlay = overlay.GetComponent<BackOverlay>();

            GameObject content = new GameObject("Content");
            content.transform.SetParent(_root.transform);
            _content = content.AddComponent<CanvasGroup>();
        }

        [TearDown]
        public void TearDown()
        {
            DOTween.KillAll();
            Object.DestroyImmediate(_root);
        }

        [Test]
        public void ShowImmediately_ShowsTheOverlayWithTheContent()
        {
            TestWindow window = AddWindow<TestWindow>();
            window.HideImmediately();

            window.ShowImmediately();

            Assert.IsTrue(_overlay.gameObject.activeSelf);
            Assert.AreEqual(1f, _overlay.Group.alpha);
            Assert.IsTrue(_overlay.Group.blocksRaycasts);
        }

        [Test]
        public void HideImmediately_HidesTheOverlayWithTheContent()
        {
            TestWindow window = AddWindow<TestWindow>();

            window.HideImmediately();

            Assert.IsFalse(_overlay.gameObject.activeSelf);
            Assert.AreEqual(0f, _overlay.Group.alpha);
        }

        [Test]
        public void Show_FadesTheOverlayInWithTheContent()
        {
            TestWindow window = AddWindow<TestWindow>();
            window.HideImmediately();

            window.Show();

            Assert.IsTrue(_overlay.gameObject.activeSelf);
            Assert.AreEqual(0f, _overlay.Group.alpha);

            DOTween.CompleteAll();

            Assert.AreEqual(1f, _overlay.Group.alpha);
            Assert.AreEqual(_content.alpha, _overlay.Group.alpha);
        }

        [Test]
        public void Hide_TakesNoTapsOnTheOverlayWhileFading()
        {
            TestWindow window = AddWindow<TestWindow>();
            window.ShowImmediately();

            window.Hide();

            Assert.IsFalse(_overlay.Group.blocksRaycasts);

            DOTween.CompleteAll();

            Assert.IsFalse(_overlay.gameObject.activeSelf);
        }

        [Test]
        public void OverlayTap_HidesTheWindow()
        {
            TestWindow window = AddWindow<TestWindow>();
            window.ShowImmediately();

            _overlay.GetComponent<Button>().onClick.Invoke();
            DOTween.CompleteAll();

            Assert.IsFalse(window.IsShown);
            Assert.IsFalse(_content.gameObject.activeSelf);
            Assert.IsFalse(_overlay.gameObject.activeSelf);
        }

        [Test]
        public void OverlayTap_GoesToTheWindowOverride()
        {
            OverlayClickCountingWindow window = AddWindow<OverlayClickCountingWindow>();
            window.ShowImmediately();

            _overlay.GetComponent<Button>().onClick.Invoke();

            Assert.AreEqual(1, window.OverlayClicks);
            Assert.IsTrue(window.IsShown);
        }

        [Test]
        public void OverlayTap_ReachesTheWindowOnce_AfterManyShows()
        {
            OverlayClickCountingWindow window = AddWindow<OverlayClickCountingWindow>();
            window.ShowImmediately();
            window.HideImmediately();
            window.Show();

            _overlay.GetComponent<Button>().onClick.Invoke();

            Assert.AreEqual(1, window.OverlayClicks);
        }

        private T AddWindow<T>() where T : BaseUIWindow
        {
            T window = _root.AddComponent<T>();
            SerializedObject serialized = new SerializedObject(window);
            serialized.FindProperty("_content").objectReferenceValue = _content;
            serialized.FindProperty("_backOverlay").objectReferenceValue = _overlay;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return window;
        }
    }
}
