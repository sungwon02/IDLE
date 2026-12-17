using UnityEngine;

namespace IdleGame.Presentation
{
    /// <summary>
    /// 화면 배율과 논리 해상도 (02_tech_design §3.6): 배율 = (기기 가로 ÷ 360)의 정수 부분, 논리 가로 = 기기 가로 ÷ 배율.
    /// 좌표는 모두 "논리 픽셀"이고 원점은 화면 왼쪽 아래다. 월드(스프라이트)와 UI가 같은 좌표를 쓴다.
    /// 1 월드 단위 = 32 논리 픽셀 (PPU 32).
    /// 논리 가로가 홀수(예: 393)여도 화면 왼쪽 아래가 픽셀 경계에 오도록 카메라를 화면 가운데에 둔다
    /// (URP Pixel Perfect Camera는 홀수 해상도에서 어긋날 수 있다고 경고해서 직접 맞춘다).
    /// </summary>
    public sealed class ScreenLayout
    {
        public const int Ppu = 32;
        public const int RefWidth = 360;
        public const float HudHeight = 60;
        public const float BattleHeight = 288;
        public const float GroundHeight = 64;
        /// <summary>"목표" 줄 (전투 화면 아래쪽 땅 띠 위에 겹침). 줄 그림 28px 안에 12px·10px 두 줄이 위아래 여유를 두고 들어간다.</summary>
        public const float GoalBarHeight = 32;
        /// <summary>맨 아래 탭 바 (안전 영역 위 부분).</summary>
        public const float TabBarHeight = 52;

        /// <summary>테스트용 화면 크기 (스크린샷: 아이폰 크기를 그림으로 뽑을 때). null이면 실제 화면.</summary>
        public static (int width, int height, Rect safe)? Override;

        public int PixelWidth { get; private set; }
        public int PixelHeight { get; private set; }
        public int Scale { get; private set; }
        public float Width { get; private set; }
        public float Height { get; private set; }
        public float SafeTop { get; private set; }
        public float SafeBottom { get; private set; }
        public float SafeLeft { get; private set; }
        public float SafeRight { get; private set; }

        public static ScreenLayout Current()
        {
            if (Override.HasValue)
            {
                var o = Override.Value;
                return Compute(o.width, o.height, o.safe);
            }
            return Compute(Screen.width, Screen.height, Screen.safeArea);
        }

        public static ScreenLayout Compute(int pixelWidth, int pixelHeight, Rect safe)
        {
            var l = new ScreenLayout { PixelWidth = pixelWidth, PixelHeight = pixelHeight };
            l.Scale = Mathf.Max(1, Mathf.Min(pixelWidth / RefWidth, pixelHeight / RefWidth));
            l.Width = pixelWidth / (float)l.Scale;
            l.Height = pixelHeight / (float)l.Scale;
            l.SafeLeft = Mathf.Ceil(safe.xMin / l.Scale);
            l.SafeRight = Mathf.Ceil((pixelWidth - safe.xMax) / l.Scale);
            l.SafeBottom = Mathf.Ceil(safe.yMin / l.Scale);
            l.SafeTop = Mathf.Ceil((pixelHeight - safe.yMax) / l.Scale);
            return l;
        }

        /// <summary>전투 영역 위쪽 (화면 아래에서 잰 높이).</summary>
        public float BattleTop => Mathf.Floor(Height - SafeTop - HudHeight);

        /// <summary>전투 영역 아래쪽 = 아래 패널 위쪽.</summary>
        public float BattleBottom => BattleTop - BattleHeight;

        /// <summary>캐릭터가 서는 땅의 높이.</summary>
        public float GroundY => BattleBottom + GroundHeight;

        public void ApplyTo(Camera cam)
        {
            cam.orthographic = true;
            cam.orthographicSize = Height / 2f / Ppu;
            cam.transform.position = new Vector3(Width / 2f / Ppu, Height / 2f / Ppu, -10f);
        }

        public static Vector3 ToWorld(float x, float y) => new Vector3(Mathf.Round(x) / Ppu, Mathf.Round(y) / Ppu, 0f);
    }
}
