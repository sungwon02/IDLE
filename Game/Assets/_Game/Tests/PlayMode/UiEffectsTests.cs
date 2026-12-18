using IdleGame.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace IdleGame.Tests
{
    /// <summary>
    /// UI 연출의 시간 계산 (UI v1 다듬기, 비평 3·5·6번): 재화 칸 숫자 올리기(TweenCounter), 꾹 누르기 반복 시각(RepeatSchedule),
    /// 보스 체력 막대의 깎인 양 잔상(Bar.EnableTrail).
    /// </summary>
    public class UiEffectsTests
    {
        [Test]
        public void Counter_GainWaitsForArrival_ThenRisesOverRiseTime()
        {
            var c = new TweenCounter();
            c.SetTarget(100);
            Assert.AreEqual(100, c.Shown);

            c.SetTarget(150);   // 벌었다: 재화가 날아오는 동안 숫자는 그대로
            Assert.IsFalse(c.Tick(0.3f));
            Assert.AreEqual(100, c.Shown);

            c.Release();        // 첫 개가 닿았다: 0.3초 동안 올라간다
            Assert.IsTrue(c.Tick(TweenCounter.RiseTime / 2));
            Assert.AreEqual(125, c.Shown, 0.01);
            c.Tick(TweenCounter.RiseTime / 2);
            Assert.AreEqual(150, c.Shown);
            Assert.IsFalse(c.Tick(0.1f));
        }

        [Test]
        public void Counter_WithoutArrival_StartsAfterMaxWait()
        {
            var c = new TweenCounter();
            c.SetTarget(0);
            c.SetTarget(10);    // 날아오는 연출이 없는 경우 (테스트 메뉴로 원 추가 등)
            c.Tick(TweenCounter.MaxWait - 0.01f);
            Assert.AreEqual(0, c.Shown);
            c.Tick(0.02f);
            Assert.Greater(c.Shown, 0);
            c.Tick(TweenCounter.RiseTime);
            Assert.AreEqual(10, c.Shown);
        }

        [Test]
        public void Counter_SpendingShowsAtOnce()
        {
            var c = new TweenCounter();
            c.SetTarget(500);
            c.SetTarget(120);   // 강화에 썼다: 바로 맞춘다
            Assert.AreEqual(120, c.Shown);
            Assert.IsFalse(c.Tick(0.1f));
        }

        [Test]
        public void Hold_FirstRepeatAfterDelay_ThenSlow_ThenFast()
        {
            var s = new RepeatSchedule();
            s.Reset();
            Assert.AreEqual(0, s.Advance(0.34f));
            Assert.AreEqual(1, s.Advance(0.02f));   // 0.36초: 첫 반복 (0.35)
            Assert.AreEqual(0, s.Advance(0.10f));   // 0.46초: 다음은 0.47
            Assert.AreEqual(1, s.Advance(0.02f));   // 0.48초

            // 3초 동안 누르면: 1.5초 전에는 0.12초마다(0.35~1.43, 그리고 1.55), 그 뒤 0.06초마다
            var f = new RepeatSchedule();
            f.Reset();
            int n = 0;
            for (int i = 0; i < 300; i++) n += f.Advance(0.01f);
            Assert.That(n, Is.InRange(34, 36), "3초 동안 반복 횟수");
        }

        [Test]
        public void Hold_LongFrameDoesNotBurstBuy()
        {
            var s = new RepeatSchedule();
            s.Reset();
            Assert.AreEqual(2, s.Advance(2.0f), "한 프레임에 최대 2번");
            Assert.AreEqual(0, s.Advance(0.01f), "밀린 반복은 버린다");
        }

        [Test]
        public void BossHpTrail_HoldsThenShrinksToTheFill()
        {
            var go = new GameObject("TrailTest", typeof(RectTransform));
            try
            {
                var bar = new Bar(go.transform, "Bar", Color.red);
                bar.Root.sizeDelta = new Vector2(102, 16);   // 안쪽 100px
                bar.EnableTrail(Color.yellow);
                bar.Set(1);
                Assert.AreEqual(100, bar.FillPixels);
                Assert.AreEqual(100, bar.TrailPixels);

                bar.Set(0.6);       // 맞았다: 앞 채움은 바로 60, 잔상은 100에 머문다
                Assert.AreEqual(60, bar.FillPixels);
                bar.Tick(0.19f);
                Assert.AreEqual(100, bar.TrailPixels, "0.2초 동안 머문다");
                bar.Tick(0.02f);
                bar.Tick(0.125f);   // 줄어드는 0.25초의 절반
                Assert.That(bar.TrailPixels, Is.InRange(75f, 85f));
                bar.Tick(0.2f);
                Assert.AreEqual(60, bar.TrailPixels, "앞 채움까지 줄어든다");

                bar.Set(1);         // 늘면 잔상 없이 같이
                Assert.AreEqual(100, bar.TrailPixels);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
