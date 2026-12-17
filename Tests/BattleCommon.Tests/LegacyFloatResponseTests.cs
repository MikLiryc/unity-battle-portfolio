using System.Globalization;
using System.IO;
using System.Text.Json;
using BattleCommon;
using NUnit.Framework;

public class LegacyFloatResponseTests
{
    private const string MOCK_RESPONSE_FOLDER = "Assets/BattleSample/MockResponses";

    private class MockResponse
    {
        public int RandomSeed { get; set; }
        public CharacterInfo AllyInfo { get; set; }
        public CharacterInfo EnemyInfo { get; set; }
        public CharacterInfo ServerEnemyInfo { get; set; }
    }

    [Test]
    public void FloatTruncation_LosesOneTenThousandth()
    {
        // 상수끼리 곱하면 컴파일할 때 미리 계산될 수 있기 때문에 실행 중에 읽은 값으로 곱함
        var coefficient = float.Parse("1.18", CultureInfo.InvariantCulture);

        Assert.AreEqual(11799, (int)(coefficient * 10000f));
        Assert.AreEqual(11800, MathUtils.ToRate(1.18));
    }

    [Test]
    public void LegacyFloatResponse_ServerAndClientResultsDiffer()
    {
        // 시뮬레이터가 캐릭터 체력을 바꾸기 때문에 서버, 클라이언트 계산마다 응답 새로 읽음
        var clientResponse = LoadMockResponse("battle_legacy_float.json");
        var serverResponse = LoadMockResponse("battle_legacy_float.json");
        Assert.AreEqual(11800, clientResponse.EnemyInfo.NormalSkill.SkillPower);
        Assert.AreEqual(11799, serverResponse.ServerEnemyInfo.NormalSkill.SkillPower);

        var clientReport = BattleSimulator.Simulate(clientResponse.RandomSeed, clientResponse.AllyInfo, clientResponse.EnemyInfo);
        var serverReport = BattleSimulator.Simulate(serverResponse.RandomSeed, serverResponse.AllyInfo, serverResponse.ServerEnemyInfo);

        // 적 일반 스킬 피해가 1씩 달라져서 이 시드에서는 아군 남은 체력만 1 차이
        Assert.AreEqual(1, serverReport.AllyInfo.CurrentHealthPoint - clientReport.AllyInfo.CurrentHealthPoint);
        Assert.AreEqual(clientReport.EnemyInfo.CurrentHealthPoint, serverReport.EnemyInfo.CurrentHealthPoint);
        Assert.AreEqual(clientReport.BattleResult, serverReport.BattleResult);
        Assert.AreEqual(clientReport.TurnCount, serverReport.TurnCount);
    }

    [Test]
    public void NormalResponse_HasNoServerOnlyData()
    {
        Assert.IsNull(LoadMockResponse("battle_normal.json").ServerEnemyInfo);
    }

    private static MockResponse LoadMockResponse(string fileName)
    {
        // 테스트 실행 폴더(bin/...)에서 저장소 루트까지 올라가면서 찾음
        var directory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (!Directory.Exists(Path.Combine(directory.FullName, MOCK_RESPONSE_FOLDER)))
        {
            directory = directory.Parent;
        }

        var json = File.ReadAllText(Path.Combine(directory.FullName, MOCK_RESPONSE_FOLDER, fileName));
        return JsonSerializer.Deserialize<MockResponse>(json);
    }
}
