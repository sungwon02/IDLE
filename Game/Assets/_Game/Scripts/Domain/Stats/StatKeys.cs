namespace IdleGame.Domain
{
    /// <summary>원으로 올리는 스탯 8종 (D54). 순서는 저장·화면에서 쓰는 순서.</summary>
    public enum StatId
    {
        Atk,
        Hp,
        CritRate,
        CritDmg,
        AtkSpeed,
        MoveSpeed,
        WonGain,
        ExpGain,
    }

    /// <summary>레벨업 SP로 올리는 스탯 3종 (D55).</summary>
    public enum SpStatId
    {
        Atk,
        Hp,
        CritDmg,
    }

    /// <summary>스탯과 데이터 파일·저장 파일의 이름("atk" 등)을 잇는다.</summary>
    public static class StatKeys
    {
        public const int WonCount = 8;
        public const int SpCount = 3;

        static readonly string[] WonKeys = { "atk", "hp", "critRate", "critDmg", "atkSpeed", "moveSpeed", "wonGain", "expGain" };
        static readonly string[] SpKeys = { "atk", "hp", "critDmg" };

        public static string Key(StatId id) => WonKeys[(int)id];

        public static string Key(SpStatId id) => SpKeys[(int)id];

        public static bool TryParse(string key, out StatId id)
        {
            for (int i = 0; i < WonKeys.Length; i++)
            {
                if (WonKeys[i] == key)
                {
                    id = (StatId)i;
                    return true;
                }
            }
            id = default;
            return false;
        }

        public static bool TryParse(string key, out SpStatId id)
        {
            for (int i = 0; i < SpKeys.Length; i++)
            {
                if (SpKeys[i] == key)
                {
                    id = (SpStatId)i;
                    return true;
                }
            }
            id = default;
            return false;
        }
    }
}
