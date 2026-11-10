#if UNITY_EDITOR
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace DaCapo.Editor.Gpt
{
    // Editor-only client of the official Codex app-server. Credentials stay with Codex.
    public sealed class DaCapoGptWindow : EditorWindow
    {
        [Serializable]
        private sealed class ChatLine
        {
            public string role;
            public string text;
            public string itemId;
        }

        private sealed class Pending
        {
            public Action<JToken> done;
            public Action<JToken> failed;
        }

        [SerializeField] private List<ChatLine> history = new List<ChatLine>();
        [SerializeField] private string draft = "";
        [SerializeField] private string threadId;
        [SerializeField] private bool reconnect;
        private readonly ConcurrentQueue<string> incoming = new ConcurrentQueue<string>();
        private readonly ConcurrentQueue<string> diagnostics = new ConcurrentQueue<string>();
        private readonly Dictionary<int, Pending> pending = new Dictionary<int, Pending>();
        private readonly List<JObject> approvals = new List<JObject>();
        private readonly Dictionary<string, string> questionAnswers = new Dictionary<string, string>();
        private Process backend;
        private StreamWriter backendInput;
        private string status = "연결 전";
        private string currentTurn;
        private string diagnosticText = "";
        private int requestId;
        private int generation;
        private bool ready;
        private bool connecting;
        private bool busy;
        private bool settingsOpen;
        private Vector2 scroll;
        private GUIStyle bodyStyle;

        [MenuItem("Window/DaCapo/GPT Chat")]
        public static void Open()
        {
            var window = GetWindow<DaCapoGptWindow>();
            window.titleContent = new GUIContent("GPT Unity");
            window.minSize = new Vector2(430, 450);
            window.Show();
        }

        [MenuItem("Window/DaCapo/Create Forest Background (Offline)")]
        private static void OfflineBackground()
        {
            try { UnityGptTools.CreateBackground(new JObject { ["theme"] = "forest" }); }
            catch (Exception e) { EditorUtility.DisplayDialog("배경 만들기", e.Message, "확인"); }
        }

        private void OnEnable()
        {
            EditorApplication.update += Tick;
            if (reconnect) EditorApplication.delayCall += ConnectIfOpen;
        }

        private void ConnectIfOpen()
        {
            if (this != null && backend == null) Connect();
        }

        private void OnDisable()
        {
            EditorApplication.update -= Tick;
            EditorApplication.delayCall -= ConnectIfOpen;
            StopBackend();
        }

        private void OnGUI()
        {
            if (bodyStyle == null)
                bodyStyle = new GUIStyle(EditorStyles.wordWrappedLabel) { richText = false, fontSize = 13 };

            EditorGUILayout.Space(6);
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("GPT Unity", EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();
                GUILayout.Label(status, GUILayout.MaxWidth(235));
                using (new EditorGUI.DisabledScope(connecting || busy))
                {
                    if (GUILayout.Button(ready ? "다시 연결" : "연결", EditorStyles.toolbarButton)) Connect();
                    if (GUILayout.Button("새 대화", EditorStyles.toolbarButton))
                    {
                        threadId = null;
                        history.Clear();
                        Connect();
                    }
                }
            }

            EditorGUILayout.HelpBox("Unity 씬과 스크립트 작업을 한국어로 요청하세요. 씬 변경은 Ctrl+Z로 되돌릴 수 있습니다. 저장은 직접 해주세요.", MessageType.Info);

            using (new EditorGUI.DisabledScope(busy || connecting))
            {
                bool enabled = EditorGUILayout.ToggleLeft("GPT가 승인 요청 자동 검토", AutoReviewEnabled);
                if (enabled != AutoReviewEnabled)
                {
                    EditorPrefs.SetBool(AutoReviewPreferenceKey, enabled);
                    if (ready) Connect();
                }
            }
            EditorGUILayout.LabelField(AutoReviewEnabled
                ? "GPT가 필요한 승인을 검토하고 작업을 이어갑니다. 추가 판단이 필요한 요청은 직접 확인합니다."
                : "승인이 필요한 작업은 아래 확인 버튼으로 직접 결정합니다.", EditorStyles.wordWrappedMiniLabel);

            scroll = EditorGUILayout.BeginScrollView(scroll);
            if (history.Count == 0)
                EditorGUILayout.LabelField("예: 2D 숲 배경 만들어줘 / 현재 씬 설명해줘 / 플레이어 이동 스크립트 만들어줘", bodyStyle);
            foreach (var line in history)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField(line.role, EditorStyles.boldLabel);
                    float width = Mathf.Max(180, position.width - 54);
                    float height = bodyStyle.CalcHeight(new GUIContent(line.text ?? ""), width);
                    EditorGUILayout.SelectableLabel(line.text ?? "", bodyStyle, GUILayout.Height(Mathf.Max(20, height)));
                }
            }
            EditorGUILayout.EndScrollView();

            DrawApprovals();

            using (new EditorGUI.DisabledScope(busy || connecting))
            {
                GUI.SetNextControlName("gptPrompt");
                draft = EditorGUILayout.TextArea(draft, GUILayout.MinHeight(66), GUILayout.MaxHeight(120));
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(!ready || busy || string.IsNullOrWhiteSpace(draft)))
                    if (GUILayout.Button("보내기", GUILayout.Height(29))) SendPrompt(draft);
                using (new EditorGUI.DisabledScope(!ready || busy))
                    if (GUILayout.Button("2D 숲 배경 만들기", GUILayout.Height(29)))
                        SendPrompt("현재 씬에 보기 좋은 2D 숲 배경을 만들어줘. 기존 오브젝트는 유지하고 새 배경 그룹을 추가해줘. 가능하면 Unity 배경 도구를 사용하고, 씬은 저장하지 말아줘.");
                using (new EditorGUI.DisabledScope(!busy))
                    if (GUILayout.Button("중지", GUILayout.Height(29))) Interrupt();
            }

            settingsOpen = EditorGUILayout.Foldout(settingsOpen, "연결 설정 / 진단", true);
            if (settingsOpen)
            {
                EditorGUILayout.LabelField("기존 ChatGPT/Codex 로그인을 사용합니다. API 키를 프로젝트에 저장하지 않습니다.", EditorStyles.wordWrappedMiniLabel);
                string key = "DaCapo.GPT.CodexPath";
                string path = EditorPrefs.GetString(key, "");
                string edited = EditorGUILayout.TextField("Codex 실행 파일", path);
                if (edited != path) EditorPrefs.SetString(key, edited);
                if (GUILayout.Button("실행 파일 선택"))
                {
                    string selected = EditorUtility.OpenFilePanel("codex.exe 선택", "", "exe");
                    if (!string.IsNullOrEmpty(selected)) EditorPrefs.SetString(key, selected);
                }
                EditorGUILayout.LabelField("비워두면 VS Code의 OpenAI 확장에서 자동으로 찾습니다.", EditorStyles.wordWrappedMiniLabel);
                if (!string.IsNullOrEmpty(diagnosticText))
                    EditorGUILayout.TextArea(diagnosticText, GUILayout.Height(70));
            }
            EditorGUILayout.Space(4);
        }

        private void DrawApprovals()
        {
            if (approvals.Count == 0) return;
            var request = approvals[0];
            string method = (string)request["method"];
            var parameters = request["params"] as JObject ?? new JObject();
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (method == "item/tool/requestUserInput" || method == "tool/requestUserInput")
                {
                    EditorGUILayout.LabelField("추가 정보가 필요합니다", EditorStyles.boldLabel);
                    foreach (var question in parameters["questions"] as JArray ?? new JArray())
                    {
                        string id = (string)question["id"] ?? "question";
                        EditorGUILayout.LabelField((string)question["question"] ?? id, bodyStyle);
                        var options = question["options"] as JArray;
                        if (options != null)
                            foreach (var option in options)
                                EditorGUILayout.LabelField("• " + (string)option["label"] + " — " + (string)option["description"], EditorStyles.wordWrappedMiniLabel);
                        string answer;
                        questionAnswers.TryGetValue(id, out answer);
                        questionAnswers[id] = EditorGUILayout.TextField("답변", answer ?? "");
                    }
                    if (GUILayout.Button("답변 보내기"))
                    {
                        var answers = new JObject();
                        foreach (var q in parameters["questions"] as JArray ?? new JArray())
                        {
                            string id = (string)q["id"] ?? "question";
                            string answer;
                            questionAnswers.TryGetValue(id, out answer);
                            answers[id] = new JObject { ["answers"] = new JArray(answer ?? "") };
                        }
                        Respond(request["id"], new JObject { ["answers"] = answers });
                        approvals.RemoveAt(0);
                        questionAnswers.Clear();
                    }
                    return;
                }

                EditorGUILayout.LabelField("GPT가 작업 승인을 요청했습니다", EditorStyles.boldLabel);
                string details = parameters.ToString(Formatting.Indented);
                EditorGUILayout.TextArea(details.Length > 6000 ? details.Substring(0, 6000) : details, GUILayout.Height(100));
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("이번 작업 승인")) ResolveApproval(request, true);
                    if (GUILayout.Button("거절")) ResolveApproval(request, false);
                }
            }
        }

        private void ResolveApproval(JObject request, bool accept)
        {
            Respond(request["id"], new JObject { ["decision"] = accept ? "accept" : "decline" });
            approvals.RemoveAt(0);
        }

        private void AddLine(string role, string text, string itemId = null)
        {
            history.Add(new ChatLine { role = role, text = text, itemId = itemId });
            if (history.Count > 180) history.RemoveAt(0);
            scroll.y = float.MaxValue;
            Repaint();
        }

        private static string ProjectRoot => Directory.GetParent(Application.dataPath).FullName;
        private static string AutoReviewPreferenceKey => "DaCapo.GPT.AutoReview." + ProjectRoot;
        private static bool AutoReviewEnabled => EditorPrefs.GetBool(AutoReviewPreferenceKey, true);

        public static string FindCodex()
        {
            string configured = EditorPrefs.GetString("DaCapo.GPT.CodexPath", "");
            if (!string.IsNullOrEmpty(configured) && File.Exists(configured)) return configured;
            string extensions = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".vscode", "extensions");
            if (Directory.Exists(extensions))
                foreach (string directory in Directory.GetDirectories(extensions, "openai.chatgpt-*").OrderByDescending(Directory.GetLastWriteTimeUtc))
                {
                    string candidate = Path.Combine(directory, "bin", "windows-x86_64", "codex.exe");
                    if (File.Exists(candidate)) return candidate;
                }
            foreach (string directory in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
            {
                if (string.IsNullOrWhiteSpace(directory)) continue;
                string candidate = Path.Combine(directory.Trim('"'), "codex.exe");
                if (File.Exists(candidate)) return candidate;
            }
            throw new FileNotFoundException("Codex를 찾지 못했습니다. VS Code에 OpenAI 공식 Codex 확장을 설치하거나 실행 파일을 선택해주세요.");
        }

        private void Connect()
        {
            StopBackend();
            connecting = true;
            status = "연결 중…";
            int connection = generation;
            try
            {
                var start = new ProcessStartInfo
                {
                    FileName = FindCodex(), Arguments = "app-server --listen stdio://",
                    WorkingDirectory = ProjectRoot, UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8
                };
                backend = new Process { StartInfo = start };
                backend.OutputDataReceived += (_, e) => { if (connection == generation && e.Data != null) incoming.Enqueue(e.Data); };
                backend.ErrorDataReceived += (_, e) => { if (connection == generation && e.Data != null) diagnostics.Enqueue(e.Data); };
                backend.Start();
                backendInput = new StreamWriter(backend.StandardInput.BaseStream, new UTF8Encoding(false)) { AutoFlush = true };
                backend.BeginOutputReadLine();
                backend.BeginErrorReadLine();
                Request("initialize", new JObject
                {
                    ["clientInfo"] = new JObject { ["name"] = "dacapo_unity_editor", ["title"] = "DaCapo Unity GPT", ["version"] = "0.1.0" },
                    ["capabilities"] = new JObject { ["experimentalApi"] = true }
                }, _ =>
                {
                    Send(new JObject { ["method"] = "initialized", ["params"] = new JObject() });
                    Request("account/read", new JObject { ["refreshToken"] = false }, account =>
                    {
                        if (account["account"] == null || account["account"].Type == JTokenType.Null)
                        {
                            connecting = false;
                            status = "로그인이 필요합니다";
                            AddLine("안내", "VS Code의 Codex 패널에서 Sign in with ChatGPT로 로그인한 뒤 이 창에서 연결을 눌러주세요.");
                            return;
                        }
                        BeginThread();
                    });
                });
            }
            catch (Exception e) { StopBackend(); Fail(e.Message); }
        }

        private void BeginThread()
        {
            var parameters = new JObject
            {
                ["cwd"] = ProjectRoot,
                ["sandbox"] = "workspace-write",
                ["approvalPolicy"] = "on-request",
                ["approvalsReviewer"] = AutoReviewEnabled ? "auto_review" : "user",
                ["developerInstructions"] = UnityGptTools.Instructions,
                ["dynamicTools"] = UnityGptTools.Definitions()
            };
            string method = "thread/start";
            if (!string.IsNullOrEmpty(threadId))
            {
                method = "thread/resume";
                parameters["threadId"] = threadId;
                parameters.Remove("dynamicTools"); // Persisted tools are restored with the conversation.
            }
            Request(method, parameters, result =>
            {
                threadId = (string)result["thread"]?["id"];
                ready = !string.IsNullOrEmpty(threadId);
                connecting = false;
                reconnect = ready;
                status = ready ? "ChatGPT 연결됨" : "연결 실패";
                AddLine("안내", "연결되었습니다. 현재 Unity 프로젝트: " + Path.GetFileName(ProjectRoot));
                string reviewer = (string)result["approvalsReviewer"];
                AddLine("승인 방식", reviewer == "auto_review" ? "GPT 자동 검토가 적용되었습니다. 요청한 작업을 진행합니다." : "수동 승인 모드입니다.");
                if (AutoReviewEnabled && reviewer != "auto_review")
                    AddLine("안내", "자동 검토를 요청했지만 현재 연결에 적용되지 않았습니다. 관리 정책이나 연결 설정을 확인해주세요.");
            }, error =>
            {
                if (method == "thread/resume")
                {
                    threadId = null;
                    AddLine("안내", "이전 대화를 다시 열 수 없어 새 대화를 시작합니다.");
                    BeginThread();
                }
                else Fail((string)error["message"] ?? error.ToString());
            });
        }

        private void SendPrompt(string text)
        {
            if (!ready || busy || string.IsNullOrWhiteSpace(text)) return;
            draft = "";
            AddLine("나", text);
            busy = true;
            status = "GPT 작업 중…";
            Request("turn/start", new JObject
            {
                ["threadId"] = threadId,
                ["approvalsReviewer"] = AutoReviewEnabled ? "auto_review" : "user",
                ["input"] = new JArray(new JObject { ["type"] = "text", ["text"] = text })
            }, result => currentTurn = (string)result["turn"]?["id"]);
        }

        private void Interrupt()
        {
            if (string.IsNullOrEmpty(currentTurn)) return;
            Request("turn/interrupt", new JObject { ["threadId"] = threadId, ["turnId"] = currentTurn }, _ => { });
        }

        private void Tick()
        {
            string diagnostic;
            while (diagnostics.TryDequeue(out diagnostic))
            {
                diagnosticText += diagnostic + "\n";
                if (diagnosticText.Length > 7000) diagnosticText = diagnosticText.Substring(diagnosticText.Length - 7000);
            }
            string line;
            int count = 0;
            while (count++ < 150 && incoming.TryDequeue(out line))
            {
                try { Handle(JObject.Parse(line)); }
                catch (Exception e) { AddLine("오류", "응답 처리: " + e.Message); }
            }
            if (backend != null && backend.HasExited)
            {
                int exitCode = backend.ExitCode;
                StopBackend();
                status = "연결 종료";
                AddLine("안내", "Codex 연결이 종료되었습니다 (" + exitCode + "). 연결을 눌러 다시 시도하세요.");
            }
            if (busy || connecting || count > 1) Repaint();
        }

        private void Handle(JObject message)
        {
            string method = (string)message["method"];
            if (method == null && message["id"] != null)
            {
                Pending callback;
                int id;
                if (int.TryParse(message["id"].ToString(), out id) && pending.TryGetValue(id, out callback))
                {
                    pending.Remove(id);
                    if (message["error"] != null)
                    {
                        if (callback.failed != null) callback.failed(message["error"]);
                        else Fail((string)message["error"]["message"] ?? message["error"].ToString());
                    }
                    else callback.done?.Invoke(message["result"]);
                }
                return;
            }
            var p = message["params"] as JObject ?? new JObject();
            if (message["id"] != null)
            {
                if (method == "item/tool/call")
                {
                    string tool = (string)p["tool"];
                    try
                    {
                        var result = UnityGptTools.Execute(tool, p["arguments"] as JObject ?? new JObject());
                        Respond(message["id"], new JObject { ["success"] = true, ["contentItems"] = new JArray(new JObject { ["type"] = "inputText", ["text"] = result.ToString(Formatting.None) }) });
                        AddLine("Unity", (string)result["summary"] ?? tool + " 완료");
                    }
                    catch (Exception e)
                    {
                        Respond(message["id"], new JObject { ["success"] = false, ["contentItems"] = new JArray(new JObject { ["type"] = "inputText", ["text"] = e.Message }) });
                        AddLine("Unity", "작업 실패: " + e.Message);
                    }
                }
                else if (method == "item/commandExecution/requestApproval" || method == "item/fileChange/requestApproval" || method == "item/tool/requestUserInput" || method == "tool/requestUserInput")
                    approvals.Add(message);
                else
                    Send(new JObject { ["id"] = message["id"].DeepClone(), ["error"] = new JObject { ["code"] = -32601, ["message"] = "This Unity client does not support this request. Ask the user in chat instead." } });
                return;
            }
            if (method == "turn/started") currentTurn = (string)p["turn"]?["id"];
            if (method == "item/autoApprovalReview/started" || method == "item/autoApprovalReview/completed")
            {
                string reviewId = "review:" + (string)p["reviewId"];
                string reviewStatus = (string)p["review"]?["status"] ?? "inProgress";
                string text = reviewStatus == "approved" ? "승인됨 — 작업을 계속합니다."
                    : reviewStatus == "denied" ? "거절됨 — GPT가 다른 방법을 찾거나 필요한 확인을 요청합니다."
                    : reviewStatus == "timedOut" ? "자동 검토 시간이 초과되었습니다."
                    : reviewStatus == "aborted" ? "자동 검토가 중단되었습니다."
                    : "GPT가 승인 요청을 검토하고 있습니다…";
                string reason = (string)p["review"]?["rationale"];
                if (!string.IsNullOrWhiteSpace(reason)) text += "\n" + reason;
                var existing = history.LastOrDefault(m => m.role == "자동 검토" && m.itemId == reviewId);
                if (existing == null) AddLine("자동 검토", text, reviewId);
                else existing.text = text;
                if (busy) status = reviewStatus == "inProgress" ? "GPT 승인 검토 중…" : "GPT 작업 중…";
                Repaint();
            }
            if (method == "item/agentMessage/delta")
            {
                string itemId = (string)p["itemId"];
                var existing = history.LastOrDefault(m => m.role == "GPT" && m.itemId == itemId);
                if (existing == null) AddLine("GPT", (string)p["delta"], itemId);
                else existing.text += (string)p["delta"];
                scroll.y = float.MaxValue;
            }
            if (method == "item/completed" && (string)p["item"]?["type"] == "agentMessage")
            {
                string itemId = (string)p["item"]["id"];
                string text = (string)p["item"]["text"];
                var existing = history.LastOrDefault(m => m.role == "GPT" && m.itemId == itemId);
                if (existing == null && !string.IsNullOrEmpty(text)) AddLine("GPT", text, itemId);
                else if (existing != null && !string.IsNullOrEmpty(text)) existing.text = text;
            }
            if (method == "turn/completed")
            {
                busy = false;
                currentTurn = null;
                approvals.Clear();
                status = "ChatGPT 연결됨";
                if (p["turn"]?["error"] != null && p["turn"]["error"].Type != JTokenType.Null)
                    AddLine("오류", (string)p["turn"]["error"]["message"] ?? p["turn"]["error"].ToString());
            }
            if (method == "error")
            {
                string text = (string)p["error"]?["message"] ?? p.ToString();
                AddLine("오류", text);
            }
        }

        private void Request(string method, JObject parameters, Action<JToken> done, Action<JToken> failed = null)
        {
            int id = ++requestId;
            pending[id] = new Pending { done = done, failed = failed };
            try { Send(new JObject { ["id"] = id, ["method"] = method, ["params"] = parameters }); }
            catch (Exception e) { pending.Remove(id); Fail(e.Message); }
        }

        private void Respond(JToken id, JObject result) => Send(new JObject { ["id"] = id.DeepClone(), ["result"] = result });

        private void Send(JObject message)
        {
            if (backend == null || backend.HasExited) throw new InvalidOperationException("Codex가 연결되어 있지 않습니다.");
            backendInput.WriteLine(message.ToString(Formatting.None));
            backendInput.Flush();
        }

        private void Fail(string message)
        {
            connecting = false;
            busy = false;
            status = "오류 / 다시 연결";
            AddLine("오류", message);
        }

        private void StopBackend()
        {
            generation++;
            ready = connecting = busy = false;
            currentTurn = null;
            pending.Clear();
            approvals.Clear();
            string discarded;
            while (incoming.TryDequeue(out discarded)) { }
            if (backend == null) return;
            try
            {
                if (!backend.HasExited)
                {
                    backendInput?.Close();
                    if (!backend.WaitForExit(350)) backend.Kill();
                }
            }
            catch (Exception e) { Debug.LogWarning("GPT 연결 종료: " + e.Message); }
            finally { backend.Dispose(); backend = null; backendInput = null; }
        }
    }
}
#endif
