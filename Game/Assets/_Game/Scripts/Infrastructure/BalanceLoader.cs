using System.IO;
using IdleGame.Domain;
using Newtonsoft.Json;

namespace IdleGame.Infrastructure
{
    /// <summary>밸런스 데이터 파일(balance.json) → BalanceConfig. 값이 잘못되면 어디가 틀렸는지 알려 준다.</summary>
    public static class BalanceLoader
    {
        public static BalanceConfig Parse(string json)
        {
            var cfg = JsonConvert.DeserializeObject<BalanceConfig>(json, JsonSetup.Settings());
            if (cfg == null) throw new InvalidDataException("밸런스 데이터가 비어 있음");
            var errors = cfg.Validate();
            if (errors.Count > 0) throw new InvalidDataException("밸런스 데이터 오류: " + string.Join(" / ", errors));
            return cfg;
        }
    }
}
