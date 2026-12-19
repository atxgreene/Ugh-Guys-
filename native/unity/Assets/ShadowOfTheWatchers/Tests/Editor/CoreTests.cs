using NUnit.Framework;
using UnityEngine;
using Watchers.Core;

namespace Watchers.Tests
{
    public class CoreTests
    {
        [TestCaseSource(typeof(Scenarios), nameof(Scenarios.Names))]
        public void SimulationScenario(string name)
        {
            var data = JsonUtility.FromJson<Catalog>(Resources.Load<TextAsset>("BattleData").text);
            Scenarios.Run(name, data, s => JsonUtility.FromJson<Snapshot>(JsonUtility.ToJson(s)));
        }
    }
}
