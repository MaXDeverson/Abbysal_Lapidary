using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Orientation.Tests
{
    public sealed class OrientationTests
    {
        private sealed class OwnRect : MonoBehaviour, IOwnsRectLayout
        {
        }

        private GameObject _root;

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
                Object.DestroyImmediate(_root);
        }

        [TestCase(1920, 1080, ScreenLayout.Landscape)]
        [TestCase(1080, 1920, ScreenLayout.Portrait)]
        [TestCase(1000, 1000, ScreenLayout.Landscape)]
        public void ReadsTheShapeOfTheScreen(int width, int height, ScreenLayout expected)
        {
            Assert.AreEqual(expected, OrientationService.Read(new Vector2Int(width, height)));
        }

        [Test]
        public void ServiceReportsOnlyATurn()
        {
            var size = new Vector2Int(1920, 1080);
            var service = new OrientationService(() => size);
            var reported = new List<ScreenLayout>();
            service.Changed += reported.Add;

            service.Tick();
            size = new Vector2Int(1600, 900);
            service.Tick();
            size = Vector2Int.zero;
            service.Tick();
            Assert.IsEmpty(reported);

            size = new Vector2Int(1080, 1920);
            service.Tick();
            service.Tick();
            Assert.AreEqual(new[] { ScreenLayout.Portrait }, reported.ToArray());
            Assert.AreEqual(ScreenLayout.Portrait, service.Current);
        }

        [Test]
        public void EachLayoutComesBackAsItWasSaved()
        {
            OrientationLayout layout = MakeWindow(out RectTransform panel);
            var grid = panel.gameObject.AddComponent<GridLayoutGroup>();

            panel.sizeDelta = new Vector2(820f, 500f);
            panel.anchoredPosition = new Vector2(10f, 20f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 4;
            layout.Save(ScreenLayout.Landscape);

            panel.anchorMin = Vector2.zero;
            panel.anchorMax = Vector2.one;
            panel.sizeDelta = new Vector2(-40f, -80f);
            panel.anchoredPosition = Vector2.zero;
            grid.constraintCount = 2;
            layout.Save(ScreenLayout.Portrait);

            layout.Apply(ScreenLayout.Landscape);
            Assert.AreEqual(new Vector2(0.5f, 0.5f), panel.anchorMin);
            Assert.AreEqual(new Vector2(820f, 500f), panel.sizeDelta);
            Assert.AreEqual(new Vector2(10f, 20f), panel.anchoredPosition);
            Assert.AreEqual(4, grid.constraintCount);

            layout.Apply(ScreenLayout.Portrait);
            Assert.AreEqual(Vector2.one, panel.anchorMax);
            Assert.AreEqual(new Vector2(-40f, -80f), panel.sizeDelta);
            Assert.AreEqual(2, grid.constraintCount);
        }

        [Test]
        public void LayoutNotSavedLeavesTheWindowAsItIs()
        {
            OrientationLayout layout = MakeWindow(out RectTransform panel);
            panel.sizeDelta = new Vector2(820f, 500f);

            layout.Apply(ScreenLayout.Portrait);

            Assert.AreEqual(new Vector2(820f, 500f), panel.sizeDelta);
        }

        [Test]
        public void RectOfAnOwnerIsLeftToIt()
        {
            OrientationLayout layout = MakeWindow(out RectTransform panel);
            panel.gameObject.AddComponent<OwnRect>();
            panel.sizeDelta = new Vector2(1f, 2f);
            layout.Save(ScreenLayout.Landscape);

            panel.sizeDelta = new Vector2(3f, 4f);
            layout.Apply(ScreenLayout.Landscape);

            Assert.AreEqual(new Vector2(3f, 4f), panel.sizeDelta);
        }

        [Test]
        public void PartWithItsOwnLayoutsIsNotSaved()
        {
            OrientationLayout layout = MakeWindow(out RectTransform panel);
            panel.gameObject.AddComponent<OrientationLayout>();

            layout.Save(ScreenLayout.Landscape);

            Assert.AreEqual(1, layout.SavedCount(ScreenLayout.Landscape));
        }

        private OrientationLayout MakeWindow(out RectTransform panel)
        {
            _root = new GameObject("Window", typeof(RectTransform));
            panel = new GameObject("Panel", typeof(RectTransform)).GetComponent<RectTransform>();
            panel.SetParent(_root.transform, false);
            return _root.AddComponent<OrientationLayout>();
        }
    }
}
