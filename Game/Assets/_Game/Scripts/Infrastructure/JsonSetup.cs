using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace IdleGame.Infrastructure
{
    /// <summary>JSON 읽기·쓰기 설정을 한곳에서 정한다 (이름은 camelCase, 날짜는 문자열 그대로).</summary>
    public static class JsonSetup
    {
        public static JsonSerializerSettings Settings() => new JsonSerializerSettings
        {
            ContractResolver = new DefaultContractResolver
            {
                NamingStrategy = new CamelCaseNamingStrategy { ProcessDictionaryKeys = false, OverrideSpecifiedNames = true },
            },
            DateParseHandling = DateParseHandling.None,
            FloatParseHandling = FloatParseHandling.Double,
            MissingMemberHandling = MissingMemberHandling.Ignore,
            NullValueHandling = NullValueHandling.Include,
            Culture = CultureInfo.InvariantCulture,
        };

        public static JsonSerializer Serializer() => JsonSerializer.Create(Settings());
    }
}
