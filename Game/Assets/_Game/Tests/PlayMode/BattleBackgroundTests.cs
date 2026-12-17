using IdleGame.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace IdleGame.Tests
{
    /// <summary>
    /// 전투 배경 3겹 (원경 0.2 · 중경 0.5 · 땅 1.0, 그림은 Tools/pixel/bg_v1.py):
    /// 챕터 10개 그림이 있는지, 땅선에 맞춰 놓이는지, 겹마다 제 속도로 흐르는지, 어느 위치에서도 빈틈 없이 화면을 덮는지.
    /// </summary>
    public class BattleBackgroundTests
    {
        const int TileWidth = 256;
        static readonly string[] LayerNames = { "far", "mid", "ground" };

        Transform parent;
        ScreenLayout layout;
        BattleBackground bg;

        [SetUp]
        public void SetUp()
        {
            parent = new GameObject("BackgroundTest").transform;
            layout = ScreenLayout.Compute(1206, 2622, new Rect(0, 34 * 3, 1206, 2622 - (62 + 34) * 3));   // iPhone 17
            bg = new BattleBackground(parent, layout, new ChapterArt());
        }

        [TearDown]
        public void TearDown()
        {
            bg.Destroy();
            Object.DestroyImmediate(parent.gameObject);
        }

        Transform Tile(string name) => parent.Find("Background/" + name);
        float X(string name) => Tile(name).localPosition.x * ScreenLayout.Ppu;
        float Y(string name) => Tile(name).localPosition.y * ScreenLayout.Ppu;

        [Test]
        public void AllTenChapters_HaveThreeLayersOfTheRightSize()
        {
            int skyPart = (int)(ScreenLayout.BattleHeight - ScreenLayout.GroundHeight);   // 224
            for (int ch = 1; ch <= 10; ch++)
            {
                foreach (string name in LayerNames)
                {
                    var tex = Resources.Load<Texture2D>($"Art/Backgrounds/ch{ch:00}_{name}");
                    Assert.IsNotNull(tex, $"ch{ch:00}_{name} 그림 없음");
                    Assert.AreEqual(TileWidth, tex.width, $"ch{ch:00}_{name} 가로");
                    Assert.AreEqual(name == "ground" ? (int)ScreenLayout.GroundHeight : skyPart, tex.height, $"ch{ch:00}_{name} 세로");
                    Assert.AreEqual(FilterMode.Point, tex.filterMode, $"ch{ch:00}_{name} 점 필터");
                }
            }
        }

        [Test]
        public void Layers_SitOnTheGroundLine_AndScrollAtTheirOwnSpeeds()
        {
            bg.Show(1);
            Assert.IsTrue(bg.HasArt, "1장 배경 그림을 읽지 못함");
            Assert.AreEqual(layout.GroundY, Y("Sky"), "하늘은 땅선에서 시작");
            // 전투 화면이 흔들려도(치명타 좌우 1px) 가장자리가 비지 않게 양옆 2px씩 더 깐다
            Assert.LessOrEqual(X("Sky"), -2f, "하늘 왼쪽 여유");
            Assert.GreaterOrEqual(X("Sky") + Tile("Sky").localScale.x, layout.Width + 2, "하늘 오른쪽 여유");
            Assert.AreEqual(layout.GroundY, Y("far_0"), "원경 아래 끝 = 땅선");
            Assert.AreEqual(layout.GroundY, Y("mid_0"), "중경 아래 끝 = 땅선");
            Assert.AreEqual(layout.BattleBottom, Y("ground_0"), "땅은 전투 영역 아래 끝부터");

            bg.Place(0);
            float far = X("far_0"), mid = X("mid_0"), ground = X("ground_0");
            bg.Place(100);
            Assert.AreEqual(far - 20, X("far_0"), "원경은 0.2배");
            Assert.AreEqual(mid - 50, X("mid_0"), "중경은 0.5배");
            Assert.AreEqual(ground - 100, X("ground_0"), "땅은 1배");
        }

        [Test]
        public void Tiles_CoverTheWholeWidthWithoutGaps_AtAnyScroll()
        {
            bg.Show(1);
            foreach (float scroll in new[] { 0f, 1f, 127.5f, 255f, 256f, 333.3f, 1000.5f, 99999f })
            {
                bg.Place(scroll);
                foreach (string name in LayerNames)
                {
                    // 흔들림(좌우 1px)까지 생각해 양옆에 2px 이상 여유가 있어야 한다
                    Assert.LessOrEqual(X(name + "_0"), -2f, $"{name} 왼쪽 빈틈 (scroll {scroll})");
                    int i = 1;
                    for (; Tile($"{name}_{i}") != null; i++)
                    {
                        Assert.AreEqual(TileWidth, X($"{name}_{i}") - X($"{name}_{i - 1}"), $"{name} {i}번 이음매 (scroll {scroll})");
                    }
                    Assert.GreaterOrEqual(X($"{name}_{i - 1}") + TileWidth, layout.Width + 2, $"{name} 오른쪽 빈틈 (scroll {scroll})");
                    Assert.AreEqual(X(name + "_0"), Mathf.Round(X(name + "_0")), $"{name} 정수 픽셀 (scroll {scroll})");
                }
            }
        }
    }
}
