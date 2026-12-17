using IdleGame.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace IdleGame.Tests
{
    /// <summary>
    /// 코드로 칠하는 하늘: Unity 텍스처는 0번 줄이 맨 아래라서, 0번 줄(땅선)이 skyBottom이고 맨 위 줄이 skyTop이어야 한다.
    /// (예전에 이것을 거꾸로 계산해 하늘이 위아래 뒤집혀 칠해졌다. 배경 그림은 땅선 = skyBottom을 기준으로 그렸다.)
    /// </summary>
    public class PixelTexturesTests
    {
        static readonly Color32 Top = new Color32(10, 20, 30, 255);
        static readonly Color32 Bottom = new Color32(200, 210, 220, 255);

        [Test]
        public void SkyRows_GroundLineIsSkyBottom_TopRowIsSkyTop()
        {
            var rows = PixelTextures.SkyRows(100, Top, Bottom);
            Assert.AreEqual(Bottom, rows[0]);
            Assert.AreEqual(Top, rows[99]);
        }

        [Test]
        public void SkyRows_BandsStayInsideGradientHeight_AboveIsSkyTop()
        {
            var rows = PixelTextures.SkyRows(346, Top, Bottom, 6, 224);
            Assert.AreEqual(Bottom, rows[0]);
            Assert.AreEqual(Top, rows[223]);
            for (int y = 224; y < rows.Length; y++) Assert.AreEqual(Top, rows[y], $"{y}번 줄");

            // 띠 6개: 아래에서 위로 올라가며 색이 바뀌는 곳이 정확히 5번
            int changes = 0;
            for (int y = 1; y < 224; y++)
            {
                if (!rows[y].Equals(rows[y - 1])) changes++;
            }
            Assert.AreEqual(5, changes);
        }

        /// <summary>1장 색으로 bg_v1.py sky_rows(배경 그림의 기준 하늘)와 줄마다 같은지: 띠가 시작하는 줄과 그 색.</summary>
        [Test]
        public void SkyRows_Chapter1_MatchesTheArtReferenceRowByRow()
        {
            var top = new Color32(0x5D, 0xB8, 0xF0, 255);       // chapters.json 1장 skyTop
            var bottom = new Color32(0xBD, 0xE6, 0xFF, 255);    // 1장 skyBottom
            var rows = PixelTextures.SkyRows(346, top, bottom, 6, 224);
            // python -I: bg_v1.sky_rows(skyTop, skyBottom)를 땅선부터 센 값
            int[] starts = { 0, 38, 75, 112, 149, 186 };
            Color32[] colors =
            {
                new Color32(189, 230, 255, 255), new Color32(169, 220, 252, 255), new Color32(150, 211, 249, 255),
                new Color32(131, 202, 246, 255), new Color32(112, 193, 243, 255), new Color32(93, 184, 240, 255),
            };
            for (int b = 0; b < starts.Length; b++)
            {
                int end = b + 1 < starts.Length ? starts[b + 1] : 224;
                for (int y = starts[b]; y < end; y++) Assert.AreEqual(colors[b], rows[y], $"{y}번 줄 ({b}번 띠)");
            }
        }

        /// <summary>섞은 값이 딱 정수가 되는 경계 (25 → 0의 3/5 지점 = 10): float로 섞으면 9가 될 수 있다.</summary>
        [Test]
        public void SkyRows_ExactBandValues_AreNotRoundedDown()
        {
            var rows = PixelTextures.SkyRows(6, new Color32(0, 0, 0, 255), new Color32(25, 25, 25, 255));
            byte[] expected = { 25, 20, 15, 10, 5, 0 };                // bg_v1.sky_rows((0,0,0), (25,25,25), h=6)
            for (int y = 0; y < 6; y++) Assert.AreEqual(expected[y], rows[y].r, $"{y}번 줄");
        }
    }
}
