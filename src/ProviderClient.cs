using System;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace FreefallWin
{
    internal sealed class ProviderClient
    {
        private const string SystemPrompt =
            "You help the user operate their desktop. Return one JSON object with exactly these top-level fields: " +
            "{\"summary\":\"short plain-language reply\",\"actions\":[...]}. Never wrap it in markdown. " +
            "When a screenshot is provided, coordinates refer to its pixel dimensions. Only propose these action " +
            "shapes: {\"type\":\"click\",\"x\":number,\"y\":number}, " +
            "{\"type\":\"type_text\",\"text\":\"...\"}, {\"type\":\"key\",\"key\":\"ENTER|TAB|ESC|BACKSPACE|" +
            "DELETE|SPACE|UP|DOWN|LEFT|RIGHT|HOME|END|PAGEUP|PAGEDOWN|CTRL+A|CTRL+F|CTRL+S|CTRL+Z|CTRL+Y\"}, " +
            "or {\"type\":\"scroll\",\"x\":number,\"y\":number,\"delta\":number}. Limit the plan to 8 actions and " +
            "each typed string to 500 characters. Never propose shell or terminal commands, opening processes, " +
            "purchases or payments, sending messages or email, deleting data, entering credentials, or other " +
            "irreversible actions; explain how the user can do those manually and return no actions. If no " +
            "screenshot is present, return no actions. Every action is shown to the user and requires separate approval.";

        private static readonly HttpClient Http = CreateHttpClient();
        private readonly JavaScriptSerializer serializer = new JavaScriptSerializer
        {
            MaxJsonLength = 12 * 1024 * 1024
        };
        private readonly AppSettings settings;

        public ProviderClient(AppSettings settings)
        {
            this.settings = settings;
        }

        public string EndpointHost
        {
            get
            {
                return EndpointPolicy.Describe(settings.Endpoint);
            }
        }

        public async Task<PlanResult> PlanTaskAsync(string task, ScreenFrame frame)
        {
            var userText = "User request:\n" + task;
            object userContent = frame == null
                ? (object)userText
                : new object[]
                {
                    new Dictionary<string, object>
                    {
                        { "type", "text" },
                        { "text", userText + "\nScreenshot dimensions: " + frame.Width + "x" + frame.Height + "." }
                    },
                    new Dictionary<string, object>
                    {
                        { "type", "image_url" },
                        { "image_url", new Dictionary<string, object> { { "url", frame.DataUrl } } }
                    }
                };

            var request = new Dictionary<string, object>
            {
                { "model", settings.Model },
                {
                    "messages",
                    new object[]
                    {
                        new Dictionary<string, object> { { "role", "system" }, { "content", SystemPrompt } },
                        new Dictionary<string, object> { { "role", "user" }, { "content", userContent } }
                    }
                },
                { "temperature", 0.1 }
            };

            var responseText = await PostJsonAsync("chat/completions", serializer.Serialize(request)).ConfigureAwait(false);
            var response = serializer.DeserializeObject(responseText) as IDictionary<string, object>;
            var choices = response == null ? null : GetSequence(response, "choices");
            var firstChoice = choices == null ? null : FirstDictionary(choices);
            var message = firstChoice == null ? null : GetDictionary(firstChoice, "message");
            var content = message == null ? null : GetString(message, "content");
            if (string.IsNullOrWhiteSpace(content))
            {
                throw new InvalidOperationException("The provider returned no assistant text. Check the selected model.");
            }

            return PlanParser.Parse(content, frame != null, frame == null ? 0 : frame.Width, frame == null ? 0 : frame.Height);
        }

        public async Task<string> TranscribeAsync(byte[] wavAudio)
        {
            if (wavAudio == null || wavAudio.Length < 44)
            {
                throw new InvalidOperationException("The recording was empty. Record a short phrase and try again.");
            }

            var uri = BuildEndpoint("audio/transcriptions");
            using (var form = new MultipartFormDataContent())
            using (var modelPart = new StringContent(settings.TranscriptionModel))
            using (var audioPart = new ByteArrayContent(wavAudio))
            using (var request = new HttpRequestMessage(HttpMethod.Post, uri))
            {
                audioPart.Headers.ContentType = new MediaTypeHeaderValue("audio/wav");
                form.Add(modelPart, "model");
                form.Add(audioPart, "file", "voice.wav");
                request.Content = form;
                AddAuthorization(request);

                using (var response = await Http.SendAsync(request).ConfigureAwait(false))
                {
                    var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    EnsureSuccess(response, body);
                    var result = serializer.DeserializeObject(body) as IDictionary<string, object>;
                    var text = result == null ? null : GetString(result, "text");
                    if (string.IsNullOrWhiteSpace(text))
                    {
                        throw new InvalidOperationException("The transcription service returned no recognized words.");
                    }

                    return text.Trim();
                }
            }
        }

        private async Task<string> PostJsonAsync(string relativePath, string json)
        {
            using (var request = new HttpRequestMessage(HttpMethod.Post, BuildEndpoint(relativePath)))
            {
                request.Content = new StringContent(json, Encoding.UTF8, "application/json");
                AddAuthorization(request);

                using (var response = await Http.SendAsync(request).ConfigureAwait(false))
                {
                    var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    EnsureSuccess(response, body);
                    return body;
                }
            }
        }

        private Uri BuildEndpoint(string relativePath)
        {
            var baseUri = EndpointPolicy.ValidateBaseUrl(settings.Endpoint);
            return new Uri(baseUri.AbsoluteUri.TrimEnd('/') + "/" + relativePath, UriKind.Absolute);
        }

        private void AddAuthorization(HttpRequestMessage request)
        {
            if (!string.IsNullOrWhiteSpace(settings.ApiKey))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey);
            }
        }

        private static HttpClient CreateHttpClient()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            return new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
            {
                Timeout = TimeSpan.FromSeconds(90)
            };
        }

        private static void EnsureSuccess(HttpResponseMessage response, string body)
        {
            if (response.IsSuccessStatusCode)
            {
                return;
            }

            var detail = string.IsNullOrWhiteSpace(body) ? response.ReasonPhrase : body;
            if (detail.Length > 700)
            {
                detail = detail.Substring(0, 700) + "...";
            }

            throw new HttpRequestException(
                "Provider request failed (" + (int)response.StatusCode + " " + response.ReasonPhrase + "): " + detail);
        }

        private static IEnumerable GetSequence(IDictionary<string, object> value, string key)
        {
            return value.ContainsKey(key) ? value[key] as IEnumerable : null;
        }

        private static IDictionary<string, object> FirstDictionary(IEnumerable sequence)
        {
            if (sequence == null)
            {
                return null;
            }

            foreach (var item in sequence)
            {
                return item as IDictionary<string, object>;
            }

            return null;
        }

        private static IDictionary<string, object> GetDictionary(IDictionary<string, object> value, string key)
        {
            return value.ContainsKey(key) ? value[key] as IDictionary<string, object> : null;
        }

        private static string GetString(IDictionary<string, object> value, string key)
        {
            return value.ContainsKey(key) ? value[key] as string : null;
        }
    }
}
