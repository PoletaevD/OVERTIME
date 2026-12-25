using System;
using UnityEditor;

namespace Overtime
{
    internal static class ShiftTrialMenus
    {
        private const string RiskFlag = "OVERTIME_RISK_DOORS";
        private const string RiskMenu = "Tools/OVERTIME/Prototypes/Risk Doors for Next Shift";

        [MenuItem(RiskMenu)]
        private static void ToggleRisk()
        {
            var on = Environment.GetEnvironmentVariable(RiskFlag) == "1";
            Environment.SetEnvironmentVariable(RiskFlag, on ? null : "1");
            Menu.SetChecked(RiskMenu, !on);
        }

        [MenuItem(RiskMenu, true)]
        private static bool ValidateRisk()
        {
            Menu.SetChecked(RiskMenu, Environment.GetEnvironmentVariable(RiskFlag) == "1");
            return !EditorApplication.isPlayingOrWillChangePlaymode;
        }
    }
}
