using System;
using System.Web.Script.Serialization;
using FreefallWin;

namespace FreefallWin.Tests
{
    internal static class SafetyChecksProgram
    {
        private static int Main()
        {
            try
            {
                ParsesAndBoundsAllowedActions();
                RejectsUnsupportedAndOutOfFrameActions();
                RejectsPointerActionsWithoutScreenContext();
                LimitsPlanLengthAndTextSize();
                RestrictsKeyPressesToAllowlist();
                RequiresHttpsForRemoteProviders();
                DoesNotSerializePlaintextProviderKey();
                Console.WriteLine("All safety checks passed.");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("Safety check failed: " + ex.Message);
                return 1;
            }
        }

        private static void ParsesAndBoundsAllowedActions()
        {
            var plan = PlanParser.Parse(
                @"{""summary"":""Open the search field."",""actions"":[{""type"":""click"",""x"":20,""y"":30},{""type"":""key"",""key"":""CTRL+F""},{""type"":""type_text"",""text"":""notes""}]}",
                true,
                1280,
                720);

            Assert(plan.Summary == "Open the search field.", "Plan summary should be retained.");
            Assert(plan.Actions.Count == 3, "All three supported actions should be retained.");
            Assert(plan.Actions[0].X == 20 && plan.Actions[0].Y == 30, "Click coordinates should be retained.");
            Assert(plan.Actions[1].Key == "CTRL+F", "Allowlisted key should be normalized.");
        }

        private static void RejectsUnsupportedAndOutOfFrameActions()
        {
            var plan = PlanParser.Parse(
                @"{""actions"":[{""type"":""shell"",""command"":""calc.exe""},{""type"":""click"",""x"":1280,""y"":20},{""type"":""scroll"",""x"":10,""y"":10,""delta"":99999},{""type"":""key"",""key"":""ALT+F4""}]}",
                true,
                1280,
                720);

            Assert(plan.Actions.Count == 0, "Unsupported or invalid actions must not be executable.");
            Assert(plan.RejectedActionCount == 4, "Every rejected action should be counted for the UI.");

            var invalidCoordinate = PlanParser.Parse(
                @"{""actions"":[{""type"":""click"",""x"":true,""y"":10}]}",
                true,
                1280,
                720);
            Assert(invalidCoordinate.Actions.Count == 0, "Boolean values must not be treated as screen coordinates.");
        }

        private static void RejectsPointerActionsWithoutScreenContext()
        {
            var plan = PlanParser.Parse(
                @"{""actions"":[{""type"":""click"",""x"":10,""y"":10},{""type"":""scroll"",""x"":5,""y"":6,""delta"":120}]}",
                false,
                0,
                0);

            Assert(plan.Actions.Count == 0, "Coordinates must be rejected when no screen frame was provided.");
            Assert(plan.RejectedActionCount == 2, "Untrusted pointer proposals should be reported.");

            var blindText = PlanParser.Parse(
                @"{""actions"":[{""type"":""type_text"",""text"":""unreviewed""},{""type"":""key"",""key"":""ENTER""}]}",
                false,
                0,
                0);
            Assert(blindText.Actions.Count == 0, "No actions should run without the screenshot used to plan them.");
            Assert(blindText.RejectedActionCount == 2, "Blind text and key actions should be reported as rejected.");
        }

        private static void LimitsPlanLengthAndTextSize()
        {
            var plan = PlanParser.Parse(
                @"{""actions"":[{""type"":""key"",""key"":""ENTER""},{""type"":""key"",""key"":""TAB""},{""type"":""key"",""key"":""ESC""},{""type"":""key"",""key"":""BACKSPACE""},{""type"":""key"",""key"":""DELETE""},{""type"":""key"",""key"":""SPACE""},{""type"":""key"",""key"":""HOME""},{""type"":""key"",""key"":""END""},{""type"":""key"",""key"":""PAGEUP""},{""type"":""type_text"",""text"":""" + new string('x', 501) + @"""}]}",
                true,
                100,
                100);

            Assert(plan.Actions.Count == 8, "At most eight actions may be approved.");
            Assert(plan.RejectedActionCount == 2, "Excess steps and overlong text should be rejected.");
        }

        private static void RestrictsKeyPressesToAllowlist()
        {
            Assert(PlanParser.IsAllowedKey("CTRL+A"), "A navigation shortcut should be allowed.");
            Assert(!PlanParser.IsAllowedKey("ALT+F4"), "Window-closing shortcuts should not be allowed.");
            Assert(!PlanParser.IsAllowedKey("CTRL+ALT+DELETE"), "System shortcuts should not be allowed.");
        }

        private static void RequiresHttpsForRemoteProviders()
        {
            Assert(
                EndpointPolicy.ValidateBaseUrl("https://api.example.test/v1").Scheme == Uri.UriSchemeHttps,
                "A remote HTTPS endpoint should be accepted.");
            Assert(
                EndpointPolicy.ValidateBaseUrl("http://127.0.0.1:11434/v1").IsLoopback,
                "A local loopback endpoint may use HTTP.");
            Assert(
                EndpointPolicy.ValidateBaseUrl("http://localhost:8000/v1").IsLoopback,
                "The localhost hostname may use HTTP.");
            AssertRejectedEndpoint("http://api.example.test/v1");
            AssertRejectedEndpoint("https://user:pass@api.example.test/v1");
        }

        private static void DoesNotSerializePlaintextProviderKey()
        {
            var settings = new AppSettings
            {
                ApiKey = "do-not-write-this-key",
                ProtectedApiKey = "encrypted-value"
            };
            var json = new JavaScriptSerializer().Serialize(settings);

            Assert(!json.Contains("do-not-write-this-key"), "Plaintext API key must be excluded from saved settings.");
            Assert(json.Contains("encrypted-value"), "Only the protected key blob may be serialized.");
        }

        private static void AssertRejectedEndpoint(string endpoint)
        {
            try
            {
                EndpointPolicy.ValidateBaseUrl(endpoint);
            }
            catch (InvalidOperationException)
            {
                return;
            }

            throw new InvalidOperationException("The endpoint should have been rejected: " + endpoint);
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition)
            {
                throw new InvalidOperationException(message);
            }
        }
    }
}
