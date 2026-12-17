using System;
using System.Collections;
using System.Globalization;
using TMPro;
using UnityEngine;
using NiceJson;
using UnityEngine.Events;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace UMI {

    /// <summary>
    /// Content type
    /// </summary>
    public enum InputContentType {
        Standard,
        Autocorrected,
        IntegerNumber,
        DecimalNumber,
        Alphanumeric,
        Name,
        EmailAddress,
        Password,
        Pin
    }

    /// <summary>
    /// Wrapper for Unity TMP_InputField
    /// Add this component on your TMP_InputField
    /// </summary>
    [RequireComponent(typeof(TMP_InputField))]
    public class MobileInputField : MobileInputReceiver {

        /// <summary>
        /// Config structure
        /// </summary>
        struct MobileInputConfig {
            public bool Multiline;
            public Color TextColor;
            public Color BackgroundColor;
            public bool ChangeCaret;
            public Color CaretColor;
            public Color HighlightColor;
            public string ContentType;
            public string InputType;
            public string KeyboardType;
            public float FontSize;
            public string Align;
            public string Placeholder;
            public Color PlaceholderColor;
            public int CharacterLimit;
        }

        /// <summary>
        /// Button type
        /// </summary>
        public enum ReturnKeyType {
            Default,
            Next,
            Done,
            Search,
            Send
        }

#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
        /// <summary>
        /// InputField create event
        /// </summary>
        const string CREATE = "CREATE_EDIT";

        /// <summary>
        /// Set focus to InputField
        /// </summary>
        const string SET_FOCUS = "SET_FOCUS";
#endif

        /// <summary>
        /// WaitForEndOfFrame
        /// </summary>
        static readonly WaitForEndOfFrame WaitForEndOfFrame = null;

        /// <summary>
        /// InputField remove event
        /// </summary>
        const string REMOVE = "REMOVE_EDIT";

        /// <summary>
        /// Set text to InputField
        /// </summary>
        const string SET_TEXT = "SET_TEXT";

        /// <summary>
        /// Set input content type
        /// </summary>
        const string SET_CONTENT_TYPE = "SET_CONTENT_TYPE";

        /// <summary>
        /// Set text color
        /// </summary>
        const string SET_TEXT_COLOR = "SET_TEXT_COLOR";

        /// <summary>
        /// Set placeholder text color
        /// </summary>
        const string SET_PTEXT_COLOR = "SET_PTEXT_COLOR";

        /// <summary>
        /// Set background color
        /// </summary>
        const string SET_BG_COLOR = "SET_BG_COLOR";

        /// <summary>
        /// Set read only state
        /// </summary>
        const string SET_READ_ONLY = "SET_READ_ONLY";

        /// <summary>
        /// Set new Rect, position, size
        /// </summary>
        const string SET_RECT = "SET_RECT";

        /// <summary>
        /// Event when InputField is focused
        /// </summary>
        const string ON_FOCUS = "ON_FOCUS";

        /// <summary>
        /// Event when InputField is unfocused
        /// </summary>
        const string ON_UNFOCUS = "ON_UNFOCUS";

        /// <summary>
        /// Set visible to InputField
        /// </summary>
        const string SET_VISIBLE = "SET_VISIBLE";

        /// <summary>
        /// Set language to keyboard
        /// </summary>
        const string SET_LANGUAGE = "SET_LANGUAGE";

        /// <summary>
        /// Set caret position
        /// </summary>
        const string SET_CARET = "SET_CARET";

        /// <summary>
        /// Event when text changing in InputField
        /// </summary>
        const string TEXT_CHANGE = "TEXT_CHANGE";

        /// <summary>
        /// Event when text end changing in InputField
        /// </summary>
        const string TEXT_END_EDIT = "TEXT_END_EDIT";

#if UNITY_ANDROID && !UNITY_EDITOR
        /// <summary>
        /// Event for Android
        /// </summary>
        const string ANDROID_KEY_DOWN = "ANDROID_KEY_DOWN";
#endif

        /// <summary>
        /// Event when Return key pressed
        /// </summary>
        const string RETURN_PRESSED = "RETURN_PRESSED";

        /// <summary>
        /// Ready event
        /// </summary>
        const string READY = "READY";

        /// <summary>
        /// Custom font name
        /// </summary>
        public string CustomFont = "default";

        /// <summary>
        /// Custom keyboard language, ISO code
        /// </summary>
        public string KeyboardLanguage = "default";

        /// <summary>
        /// Background color
        /// </summary>
        public Color BackgroundColor = Color.white;

        /// <summary>
        /// Hide and deselect input manually
        /// </summary>
        public bool IsManualHideControl = false;
        public static bool NativeViewsSuspended { get; set; }
        // A chat composer includes the send button as well as the native text field.
        public RectTransform TouchFocusScope { get; set; }

        /// <summary>
        /// "Done" button visible (for iOS)
        /// </summary>
        public bool IsWithDoneButton = false;

        /// <summary>
        /// "(x)" button visible (for iOS)
        /// </summary>
        public bool IsWithClearButton = false;

        /// <summary>
        /// Type for return button
        /// </summary>
        public ReturnKeyType ReturnKey = ReturnKeyType.Default;

        /// <summary>
        /// Action when Return pressed, for subscribe
        /// </summary>
        public Action OnReturnPressed = delegate { };

        /// <summary>
        /// Action when Focus changed
        /// </summary>
        public Action<bool> OnFocusChanged = delegate { };

        /// <summary>
        /// Event when Return pressed, for Unity inspector
        /// </summary>
        public UnityEvent OnReturnPressedEvent = null;

        /// <summary>
        /// Mobile input creation flag
        /// </summary>
        bool _isMobileInputCreated = false;
        bool _createRequested;
        bool _requestedVisible = true;
        bool _sceneVisible = true;
        public bool HasNativeFocus => _hasFocus && CanShowNative;
        bool CanShowNative => _sceneVisible && _requestedVisible && isActiveAndEnabled &&
            !MobileInput.IsApplicationPaused && !NativeViewsSuspended;

        /// <summary>
        /// Mobile input init start flag
        /// </summary>
        bool _initStarted = false;
        bool _started;
        Coroutine _initRoutine;

        /// <summary>
        /// InputField object
        /// </summary>
        TMP_InputField _inputObject = null;

        /// <summary>
        /// Text object from _inputObject
        /// </summary>
        TMP_Text _inputObjectText = null;

        /// <summary>
        /// Set focus on create flag
        /// </summary>
        bool _isFocusOnCreate = false;
        // Only the focused field may dismiss itself on an outside touch.
        bool _hasFocus;
#if UNITY_ANDROID && !UNITY_EDITOR
        Action<string> _pendingSubmit;
#endif

        /// <summary>
        /// Last field position cache
        /// </summary>
        Rect _lastRect = new Rect();

        /// <summary>
        /// Current config
        /// </summary>
        MobileInputConfig _config = new MobileInputConfig();

        /// <summary>
        /// Change , to . for float
        /// </summary>
        CultureInfo _cultureInfo = CultureInfo.InvariantCulture;

        /// <summary>
        /// Constructor
        /// </summary>
        void Awake() {
            _inputObject = GetComponent<TMP_InputField>();
            if ((object)_inputObject == null) {
#if UMI_DEBUG
                Debug.LogError($"[UMI] no found InputField for {this.name} MobileInput");
#endif
                throw new MissingComponentException();
            }
            _inputObjectText = _inputObject.textComponent;
        }

        /// <summary>
        /// Create mobile input on Start with coroutine
        /// </summary>
        protected override void Start() {
            base.Start();
            _started = true;
            if (!_initStarted) {
                _initRoutine = StartCoroutine(InitProcess());
            }
        }

        /// <summary>
        /// Show native on enable
        /// </summary>
        void OnEnable() {
            if (_createRequested) {
                ApplyNativeVisibility();
            } else if (_started && !_initStarted) {
                _initRoutine = StartCoroutine(InitProcess());
            }
        }

        /// <summary>
        /// Hide native on disable
        /// </summary>
        void OnDisable() {
            // A footer tab can be hidden before the first initialization frame.
            // Unity stops coroutines on inactive objects; allow the next enable
            // to retry instead of leaving the TMP fallback active permanently.
            if (_initRoutine != null) {
                StopCoroutine(_initRoutine);
                _initRoutine = null;
                _initStarted = false;
            }
            SetFocus(false);
            ApplyNativeVisibility();
        }

        /// <summary>
        /// Destructor
        /// </summary>
        protected override void OnDestroy() {
            RemoveNative();
            base.OnDestroy();
        }

        /// <summary>
        /// Current InputField for external access
        /// </summary>
        public TMP_InputField InputField {
            get {
                return _inputObject;
            }
        }

        /// <summary>
        /// MobileInput visible
        /// </summary>
        public bool Visible {
            get;
            private set;
        }

        /// <summary>
        /// MobileInput text
        /// </summary>
        public string Text {
            get {
                if (_inputObject == null) _inputObject = GetComponent<TMP_InputField>();
                return _inputObject == null ? string.Empty : _inputObject.text;
            }
            set {
                // The TMP field is the editor/desktop input as well as the
                // mobile text mirror. Native Ready never runs on Windows.
#if UNITY_ANDROID && !UNITY_EDITOR
                _pendingSubmit = null;
#endif
                if (_inputObject == null) {
                    _inputObject = GetComponent<TMP_InputField>();
                }
                if (_inputObject != null) {
                    _inputObject.text = value;
                }
                if (_createRequested) SetTextNative(value ?? string.Empty);
            }
        }

        // TEXT_CHANGE may still be queued when Unity receives a button tap.
        public void ReadForSubmit(Action<string> submit) {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_createRequested) {
                if (!CanShowNative || _pendingSubmit != null) return;
                _pendingSubmit = submit;
                int id = NativeInputId;
                AndroidApplication.InvokeOnUIThread(() => {
                    string draft = null;
                    try {
                        using var editable = GetEditable(id);
                        draft = editable?.Call<string>("toString");
                    } catch (Exception error) {
                        // JNI lookup failures can also be managed exceptions.
                        Debug.LogWarning($"[UMI] Draft read failed: {error.GetType().Name}");
                    }
                    AndroidApplication.InvokeOnUnityMainThread(() => {
                        if (this == null || _pendingSubmit != submit) return;
                        if (draft == null) {
                            Debug.LogWarning("[UMI] Native draft unavailable, waiting for text events.");
                            StartCoroutine(WaitForDraft(submit));
                            return;
                        }
                        _pendingSubmit = null;
                        if (CanShowNative) submit(draft);
                    });
                });
                return;
            }
#endif
            submit(Text);
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject GetEditable(int id) {
            using var plugin = new AndroidJavaClass(MobileInput.PLUGIN_PACKAGE);
            using var layout = plugin.GetStatic<AndroidJavaObject>("layout");
            using var field = layout?.Call<AndroidJavaObject>("findViewById", id);
            return field?.Call<AndroidJavaObject>("getText");
        }

        IEnumerator WaitForDraft(Action<string> submit) {
            yield return null;
            yield return null;
            if (_pendingSubmit != submit) yield break;
            _pendingSubmit = null;
            if (CanShowNative) submit(Text);
        }
#endif

        public void ClearSubmittedText(string draft) {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_createRequested) {
                int id = NativeInputId;
                if (Text == draft) _inputObject.text = string.Empty;
                AndroidApplication.InvokeOnUIThread(() => {
                    try {
                        using var editable = GetEditable(id);
                        if (editable != null) {
                            // Preserve edits made during the trip to the Unity thread.
                            if (editable.Call<string>("toString") == draft) editable.Call("clear");
                            return;
                        }
                    } catch (Exception error) {
                        Debug.LogWarning($"[UMI] Draft clear failed: {error.GetType().Name}");
                    }
                    AndroidApplication.InvokeOnUnityMainThread(() => {
                        if (this != null && string.IsNullOrEmpty(Text)) SetTextNative(string.Empty);
                    });
                });
                return;
            }
#endif
            Text = string.Empty;
        }

        /// <summary>
        /// Initialization
        /// </summary>
        IEnumerator InitProcess() {
            if (_initStarted) {
                yield break;
            }
            _initStarted = true;
            yield return WaitForEndOfFrame;
            // Once CREATE is sent, keep the guard while native Ready is pending.
            _initRoutine = null;
            PrepareNativeEdit();
#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
            _createRequested = true;
            CreateNativeEdit();
            ApplyNativeVisibility(true);
            // The visual TMP component can contain RTL presentation forms or
            // reordered glyphs. Native editors must receive only the raw value.
            if (!string.IsNullOrEmpty(_inputObject.text)) SetTextNative(_inputObject.text);
            _inputObject.placeholder.gameObject.SetActive(false);
            _inputObject.enabled = false;
            _inputObjectText.enabled = false;
#endif
        }

        /// <summary>
        /// Check position on each frame
        /// If changed - send to plugin
        /// It's need when app rotate on input field chage position
        /// </summary>
        void Update() {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (HasNativeFocus) UpdateForceKeyeventForAndroid();
#endif
            if (_inputObject != null && Visible && CanShowNative) {
#if !UNITY_EDITOR
                var touchCount = Input.touchCount;
                if (!IsManualHideControl && _hasFocus && touchCount > 0) {
                    var inputRect = TouchFocusScope != null ? TouchFocusScope : this._inputObjectText.rectTransform;
                    var canvas = inputRect.GetComponentInParent<Canvas>();
                    var camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                    for (var i = 0; i < touchCount; i++) {
                        if (Input.touches[i].phase == TouchPhase.Began && !RectTransformUtility.RectangleContainsScreenPoint(inputRect, Input.touches[i].position, camera)) {
#if UMI_DEBUG
                            Debug.Log($"[UMI] manual hide control: {IsManualHideControl}");
#endif                             
                            if (!IsManualHideControl) {
                                Hide();
                            }
                            return;
                        }
                    }
                }
#endif
                SetRectNative(_inputObjectText.rectTransform);
            }
        }

        /// <summary>
        /// Prepare config
        /// </summary>
        void PrepareNativeEdit() {
            var placeHolder = _inputObject.placeholder.GetComponent<TextMeshProUGUI>();
            _config.Placeholder = placeHolder.text;
            _config.PlaceholderColor = placeHolder.color;
            _config.CaretColor = _inputObject.caretColor;
            _config.HighlightColor = _inputObject.selectionColor;
            _config.ChangeCaret = _inputObject.customCaretColor;
            _config.CharacterLimit = _inputObject.characterLimit;
            var rect = GetScreenRectFromRectTransform(_inputObjectText.rectTransform);
            var ratio = rect.height / _inputObjectText.rectTransform.rect.height;
            _config.FontSize = ((float)_inputObjectText.fontSize) * ratio;
            _config.TextColor = _inputObjectText.color;
            _config.Align = _inputObjectText.alignment.ToString();
            _config.ContentType = _inputObject.contentType.ToString();
            _config.BackgroundColor = BackgroundColor;
            _config.Multiline = _inputObject.lineType != TMP_InputField.LineType.SingleLine;
            _config.KeyboardType = _inputObject.keyboardType.ToString();
            _config.InputType = _inputObject.inputType.ToString();
        }

        /// <summary>
        /// Get bounds and calc for current screen size
        /// </summary>
        /// <param name="rect">RectTranform object</param>
        /// <returns>Rect</returns>
        Rect GetScreenRectFromRectTransform(RectTransform rect) {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var xMin = float.PositiveInfinity;
            var xMax = float.NegativeInfinity;
            var yMin = float.PositiveInfinity;
            var yMax = float.NegativeInfinity;
            for (var i = 0; i < 4; i++) {
                Vector3 coords;
                if (rect.GetComponentInParent<Canvas>().renderMode == RenderMode.ScreenSpaceOverlay) {
                    coords = corners[i];
                } else {
                    coords = RectTransformUtility.WorldToScreenPoint(Camera.main, corners[i]);
                }
                if (coords.x < xMin) {
                    xMin = coords.x;
                }
                if (coords.x > xMax) {
                    xMax = coords.x;
                }
                if (coords.y < yMin) {
                    yMin = coords.y;
                }
                if (coords.y > yMax) {
                    yMax = coords.y;
                }
            }
            var result = new Rect(xMin, Screen.height - yMax, xMax - xMin, yMax - yMin);
            return result;
        }

        /// <summary>
        /// Text change callback
        /// </summary>
        /// <param name="text">new text</param>
        void OnTextChange(string text) {
            if (text == _inputObject.text) {
                return;
            }
            _inputObject.text = text;
        }

        /// <summary>
        /// Text change end callback
        /// </summary>
        /// <param name="text">text</param>
        void OnTextEditEnd(string text) {
            if (!IsManualHideControl) _inputObject.text = text;
            _inputObject.onEndEdit?.Invoke(_inputObject.text);
            // Native focus loss already happened. In manual chat mode a delayed
            // end-edit event must not close a keyboard the user has reopened.
            if (!IsManualHideControl) SetFocus(false);
        }

        /// <summary>
        /// Sending data to plugin
        /// </summary>
        /// <param name="data">JSON</param>
        public override void Send(JsonObject data) {
            string msg = data["msg"];
            // READY completes creation even if the Unity panel closed in transit.
            if (msg == READY) {
                if (_createRequested) Ready();
                return;
            }
            if (!_isMobileInputCreated || !CanShowNative) return;

            if (msg == TEXT_CHANGE) {
                OnTextChange(data["text"]);
            } else if (msg == ON_FOCUS) {
                _hasFocus = true;
                OnFocusChanged(true);
            } else if (msg == ON_UNFOCUS) {
                _hasFocus = false;
                OnFocusChanged(false);
            } else if (msg == TEXT_END_EDIT) {
                OnTextEditEnd(data["text"]);
            } else if (msg == RETURN_PRESSED && _hasFocus) {
                OnReturnPressed();
                OnReturnPressedEvent?.Invoke();
            }
        }

        /// <summary>
        /// Remove focus, keyboard when app lose focus
        /// </summary>
        public override void Hide() {
            if (_inputObject != null && _isMobileInputCreated) {
                SetFocus(false);
            }
        }

        /// <summary>
        /// Convert float value to InvariantCulture string
        /// </summary>
        /// <param name="value">float value</param>
        string InvariantCultureString(float value) {
            return value.ToString("G", _cultureInfo);
        }

#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
        /// <summary>
        /// Create native input field
        /// </summary>
        void CreateNativeEdit() {
            var rect = GetScreenRectFromRectTransform(_inputObjectText.rectTransform);
            var data = new JsonObject();
            data["msg"] = CREATE;
            data["x"] = InvariantCultureString(rect.x / Screen.width);
            data["y"] = InvariantCultureString(rect.y / Screen.height);
            data["width"] = InvariantCultureString(rect.width / Screen.width);
            data["height"] = InvariantCultureString(rect.height / Screen.height);
            data["character_limit"] = _config.CharacterLimit;
            data["text_color_r"] = InvariantCultureString(_config.TextColor.r);
            data["text_color_g"] = InvariantCultureString(_config.TextColor.g);
            data["text_color_b"] = InvariantCultureString(_config.TextColor.b);
            data["text_color_a"] = InvariantCultureString(_config.TextColor.a);
            data["back_color_r"] = InvariantCultureString(_config.BackgroundColor.r);
            data["back_color_g"] = InvariantCultureString(_config.BackgroundColor.g);
            data["back_color_b"] = InvariantCultureString(_config.BackgroundColor.b);
            data["back_color_a"] = InvariantCultureString(_config.BackgroundColor.a);
            data["font_size"] = InvariantCultureString(_config.FontSize);
            data["content_type"] = _config.ContentType;
            data["align"] = _config.Align;
            data["with_done_button"] = IsWithDoneButton;
            data["with_clear_button"] = IsWithClearButton;
            data["font"] = CustomFont;
            data["placeholder"] = _config.Placeholder;
            data["placeholder_color_r"] = InvariantCultureString(_config.PlaceholderColor.r);
            data["placeholder_color_g"] = InvariantCultureString(_config.PlaceholderColor.g);
            data["placeholder_color_b"] = InvariantCultureString(_config.PlaceholderColor.b);
            data["placeholder_color_a"] = InvariantCultureString(_config.PlaceholderColor.a);
            data["caret_color_r"] = InvariantCultureString(_config.CaretColor.r);
            data["caret_color_g"] = InvariantCultureString(_config.CaretColor.g);
            data["caret_color_b"] = InvariantCultureString(_config.CaretColor.b);
            data["caret_color_a"] = InvariantCultureString(_config.CaretColor.a);              
            data["highlight_color_r"] = InvariantCultureString(_config.HighlightColor.r);
            data["highlight_color_g"] = InvariantCultureString(_config.HighlightColor.g);
            data["highlight_color_b"] = InvariantCultureString(_config.HighlightColor.b);
            data["highlight_color_a"] = InvariantCultureString(_config.HighlightColor.a);  
            data["caret_color"] = _config.ChangeCaret;
            data["multiline"] = _config.Multiline;
            data["input_type"] = _config.InputType;
            data["keyboard_type"] = _config.KeyboardType;
            data["keyboard_language"] = KeyboardLanguage;
            data["return_key_type"] = ReturnKey switch {
                ReturnKeyType.Next => (JsonNode)"Next",
                ReturnKeyType.Done => (JsonNode)"Done",
                ReturnKeyType.Search => (JsonNode)"Search",
                ReturnKeyType.Send => (JsonNode)"Send",
                _ => (JsonNode)"Default",
            };           
            Execute(data);
        }
#endif

        /// <summary>
        /// New field successfully added
        /// </summary>
        void Ready() {
            _isMobileInputCreated = true;
            ApplyNativeVisibility();
            SetRectNative(_inputObjectText.rectTransform);
            if (_isFocusOnCreate) {
                SetFocus(true);
            }
        }

        /// <summary>
        /// Set text color
        /// </summary>
        public void SetTextColor(Color color) {
            var data = new JsonObject();
            data["msg"] = SET_TEXT_COLOR;
            data["color_r"] = InvariantCultureString(color.r);
            data["color_g"] = InvariantCultureString(color.g);
            data["color_b"] = InvariantCultureString(color.b);
            data["color_a"] = InvariantCultureString(color.a);
            Execute(data);
        }

        /// <summary>
        /// Set text color for placeholder
        /// </summary>
        public void SetPlaceholderTextColor(Color color) {
            var data = new JsonObject();
            data["msg"] = SET_PTEXT_COLOR;
            data["color_r"] = InvariantCultureString(color.r);
            data["color_g"] = InvariantCultureString(color.g);
            data["color_b"] = InvariantCultureString(color.b);
            data["color_a"] = InvariantCultureString(color.a);
            Execute(data);
        }

        /// <summary>
        /// Set background color
        /// </summary>
        public void SetBackgroundColor(Color color) {
            var data = new JsonObject();
            data["msg"] = SET_BG_COLOR;
            data["color_r"] = InvariantCultureString(color.r);
            data["color_g"] = InvariantCultureString(color.g);
            data["color_b"] = InvariantCultureString(color.b);
            data["color_a"] = InvariantCultureString(color.a);
            Execute(data);
        }

        /// <summary>
        /// Set content type to input
        /// </summary>
        /// <param name="type">Type</param>
        public void SetContentType(InputContentType type) {
            var data = new JsonObject();
            data["msg"] = SET_CONTENT_TYPE;
            data["type"] = type.ToString();
            Execute(data);
        }

        /// <summary>
        /// Switch readonly mode
        /// </summary>
        /// <param name="value">On/off</param>
        public void SetReadonly(bool value) {
            var data = new JsonObject();
            data["msg"] = SET_READ_ONLY;
            data["value"] = value;
            Execute(data);
        }

        /// <summary>
        /// Set language to keyboard
        /// </summary>
        /// <param name="value">ISO language code</param>
        public void SetLanguage(string value) {
            var data = new JsonObject();
            data["msg"] = SET_LANGUAGE;
            data["value"] = value;
            Execute(data);
        }

        /// <summary>
        /// Set caret position
        /// </summary>
        /// <param name="value">Position in string</param>
        public void SetCaret(int value) {
            if (_inputObject != null) {
                _inputObject.stringPosition = Mathf.Clamp(value, 0, _inputObject.text.Length);
            }
            if (!_isMobileInputCreated) return;
            var data = new JsonObject();
            data["msg"] = SET_CARET;
            data["value"] = value;
            Execute(data);
        }

        /// <summary>
        /// Set text to field
        /// </summary>
        /// <param name="text">New text</param>
        void SetTextNative(string text) {
            var data = new JsonObject();
            data["msg"] = SET_TEXT;
            data["text"] = text;
            Execute(data);
        }

        /// <summary>
        /// Remove field
        /// </summary>
        void RemoveNative() {
            if (!_createRequested) return;
            _createRequested = false;
            _isMobileInputCreated = false;
            var data = new JsonObject();
            data["msg"] = REMOVE;
            Execute(data);
        }

        /// <summary>
        /// Set new size and position
        /// </summary>
        /// <param name="inputRect">RectTransform</param>
        public void SetRectNative(RectTransform inputRect) {
            if (_inputObject == null || !_isMobileInputCreated || !Visible || !CanShowNative) return;
            var rect = GetScreenRectFromRectTransform(inputRect);
            if (_lastRect == rect) {
                return;
            }
            _lastRect = rect;
            var data = new JsonObject();
            data["msg"] = SET_RECT;
            data["x"] = InvariantCultureString(rect.x / Screen.width);
            data["y"] = InvariantCultureString(rect.y / Screen.height);
            data["width"] = InvariantCultureString(rect.width / Screen.width);
            data["height"] = InvariantCultureString(rect.height / Screen.height);
            Execute(data);
        }

        /// <summary>
        /// Set focus on field
        /// </summary>
        /// <param name="isFocus">true | false</param>
        public void SetFocus(bool isFocus) {
            isFocus &= CanShowNative;
            _isFocusOnCreate = isFocus && !_isMobileInputCreated;
#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
            if (!_isMobileInputCreated || (!isFocus && !_hasFocus)) return;
            _hasFocus = isFocus;
            var data = new JsonObject();
            data["msg"] = SET_FOCUS;
            data["is_focus"] = isFocus;
            Execute(data);
#else
            if (gameObject.activeInHierarchy) {
                if (isFocus) {
                    _inputObject.ActivateInputField();
                } else {
                    _inputObject.DeactivateInputField();
                }
            }
#endif

        }

        /// <summary>
        /// Set field visible
        /// </summary>
        /// <param name="isVisible">true | false</param>
        public void SetVisible(bool isVisible) {
            _requestedVisible = isVisible;
            ApplyNativeVisibility();
        }

        internal void RefreshNativeVisibility() => ApplyNativeVisibility();

        internal void SetSceneVisibility(bool visible) {
            _sceneVisible = visible;
            ApplyNativeVisibility();
        }

        void ApplyNativeVisibility(bool force = false) {
            if (!_createRequested) return;
            bool isVisible = CanShowNative;
            if (!isVisible) {
#if UNITY_ANDROID && !UNITY_EDITOR
                _pendingSubmit = null;
#endif
                SetFocus(false);
            }
            if (!force && Visible == isVisible) return;
            var data = new JsonObject();
            data["msg"] = SET_VISIBLE;
            data["is_visible"] = isVisible;
            Execute(data);
            Visible = isVisible;
            _lastRect = new Rect();
            if (isVisible) SetRectNative(_inputObjectText.rectTransform);
        }

#if UNITY_ANDROID && !UNITY_EDITOR

        /// <summary>
        /// Send android button state
        /// </summary>
        /// <param name="key">Code</param>
        private void ForceSendKeydownAndroid(string key) {
            var data = new JsonObject();
            data["msg"] = ANDROID_KEY_DOWN;
            data["key"] = key;
            Execute(data);
        }

        /// <summary>
        /// Keyboard handler
        /// </summary>
        private void UpdateForceKeyeventForAndroid() {
            if (Input.anyKeyDown) {
                if (Input.GetKeyDown(KeyCode.Backspace)) {
                    ForceSendKeydownAndroid("backspace");
                } else {
                    foreach (var c in Input.inputString) {
                        if (c == '\n') {
                            ForceSendKeydownAndroid("enter");
                        } else if (c >= '0' && c <= '9') {
                            ForceSendKeydownAndroid(c.ToString());
                        }
                    }
                }
            }
        }
#endif

    }
}
