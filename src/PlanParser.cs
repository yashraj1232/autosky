using System;
using System.Collections;
using System.Collections.Generic;
using System.Web.Script.Serialization;

namespace FreefallWin
{
    internal sealed class PlanResult
    {
        public string Summary { get; set; }
        public List<DesktopAction> Actions { get; set; } = new List<DesktopAction>();
        public int RejectedActionCount { get; set; }
    }

    internal sealed class DesktopAction
    {
        public string Type { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public int Delta { get; set; }
        public string Text { get; set; }
        public string Key { get; set; }
        public int FrameWidth { get; set; }
        public int FrameHeight { get; set; }

        public string Describe()
        {
            switch (Type)
            {
                case "click":
                    return "Click at " + X + ", " + Y;
                case "type_text":
                    return "Type: “" + Text + "”";
                case "key":
                    return "Press " + Key;
                case "scroll":
                    return "Scroll " + (Delta > 0 ? "down" : "up") + " at " + X + ", " + Y;
                default:
                    return "Unsupported action";
            }
        }
    }

    internal static class PlanParser
    {
        private const int MaximumActions = 8;
        private const int MaximumTextLength = 500;

        private static readonly HashSet<string> AllowedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "ENTER", "TAB", "ESC", "BACKSPACE", "DELETE", "SPACE",
            "UP", "DOWN", "LEFT", "RIGHT", "HOME", "END", "PAGEUP", "PAGEDOWN",
            "CTRL+A", "CTRL+F", "CTRL+S", "CTRL+Z", "CTRL+Y"
        };

        public static PlanResult Parse(string response, bool hasScreen, int frameWidth, int frameHeight)
        {
            if (string.IsNullOrWhiteSpace(response))
            {
                throw new InvalidOperationException("The provider returned an empty plan.");
            }

            var json = ExtractJson(response);
            var serializer = new JavaScriptSerializer { MaxJsonLength = 1024 * 1024 };
            var root = serializer.DeserializeObject(json) as IDictionary<string, object>;
            if (root == null)
            {
                throw new InvalidOperationException("The provider reply was not a JSON plan.");
            }

            var result = new PlanResult
            {
                Summary = ReadString(root, "summary")
            };
            var rawActions = root.ContainsKey("actions") ? root["actions"] as IEnumerable : null;
            if (rawActions == null)
            {
                return result;
            }

            foreach (var rawAction in rawActions)
            {
                var actionData = rawAction as IDictionary<string, object>;
                DesktopAction action;
                if (!hasScreen || actionData == null || result.Actions.Count >= MaximumActions ||
                    !TryCreateAction(actionData, hasScreen, frameWidth, frameHeight, out action))
                {
                    result.RejectedActionCount++;
                    continue;
                }

                result.Actions.Add(action);
            }

            return result;
        }

        public static bool IsAllowedKey(string key)
        {
            return !string.IsNullOrWhiteSpace(key) && AllowedKeys.Contains(key.Trim().ToUpperInvariant());
        }

        private static bool TryCreateAction(
            IDictionary<string, object> raw,
            bool hasScreen,
            int frameWidth,
            int frameHeight,
            out DesktopAction action)
        {
            action = null;
            var type = ReadString(raw, "type");
            if (string.Equals(type, "type_text", StringComparison.OrdinalIgnoreCase))
            {
                var text = ReadString(raw, "text");
                if (string.IsNullOrWhiteSpace(text) || text.Length > MaximumTextLength)
                {
                    return false;
                }

                action = new DesktopAction { Type = "type_text", Text = text, FrameWidth = frameWidth, FrameHeight = frameHeight };
                return true;
            }

            if (string.Equals(type, "key", StringComparison.OrdinalIgnoreCase))
            {
                var key = ReadString(raw, "key");
                if (!IsAllowedKey(key))
                {
                    return false;
                }

                action = new DesktopAction { Type = "key", Key = key.Trim().ToUpperInvariant() };
                return true;
            }

            if (!hasScreen || frameWidth <= 0 || frameHeight <= 0)
            {
                return false;
            }

            int x;
            int y;
            if (!TryReadInt(raw, "x", out x) || !TryReadInt(raw, "y", out y) ||
                x < 0 || y < 0 || x >= frameWidth || y >= frameHeight)
            {
                return false;
            }

            if (string.Equals(type, "click", StringComparison.OrdinalIgnoreCase))
            {
                action = new DesktopAction
                {
                    Type = "click",
                    X = x,
                    Y = y,
                    FrameWidth = frameWidth,
                    FrameHeight = frameHeight
                };
                return true;
            }

            if (string.Equals(type, "scroll", StringComparison.OrdinalIgnoreCase))
            {
                int delta;
                if (!TryReadInt(raw, "delta", out delta) || delta == 0 || Math.Abs((long)delta) > 1200)
                {
                    return false;
                }

                action = new DesktopAction
                {
                    Type = "scroll",
                    X = x,
                    Y = y,
                    Delta = delta,
                    FrameWidth = frameWidth,
                    FrameHeight = frameHeight
                };
                return true;
            }

            return false;
        }

        private static string ExtractJson(string response)
        {
            var start = response.IndexOf('{');
            var end = response.LastIndexOf('}');
            if (start < 0 || end < start)
            {
                throw new InvalidOperationException("The provider reply did not contain a JSON action plan.");
            }

            return response.Substring(start, end - start + 1);
        }

        private static string ReadString(IDictionary<string, object> data, string key)
        {
            return data.ContainsKey(key) ? data[key] as string : null;
        }

        private static bool TryReadInt(IDictionary<string, object> data, string key, out int value)
        {
            value = 0;
            if (!data.ContainsKey(key) ||
                !(data[key] is int || data[key] is long || data[key] is double || data[key] is decimal))
            {
                return false;
            }

            try
            {
                var number = Convert.ToDouble(data[key], System.Globalization.CultureInfo.InvariantCulture);
                if (double.IsNaN(number) || double.IsInfinity(number) ||
                    number < int.MinValue || number > int.MaxValue || Math.Truncate(number) != number)
                {
                    return false;
                }

                value = Convert.ToInt32(number, System.Globalization.CultureInfo.InvariantCulture);
                return true;
            }
            catch (FormatException)
            {
                return false;
            }
            catch (InvalidCastException)
            {
                return false;
            }
            catch (OverflowException)
            {
                return false;
            }
        }
    }
}
