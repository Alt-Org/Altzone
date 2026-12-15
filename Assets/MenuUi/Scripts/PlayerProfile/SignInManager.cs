using Altzone.Scripts.Config;
using Altzone.Scripts.Language;
using MenuUi.Scripts.Window;
using MenuUI.Scripts;
using Newtonsoft.Json.Linq;
using Prg.Scripts.Common.Unity;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MenuUi.Scripts.Login
{

    public class SignInManager : MonoBehaviour
    {
        [Header("Settings")]
        [SerializeField] private int _userNameMinLength;
        [SerializeField] private int _passwordMinLength;

        [Header("Windows")]
        [SerializeField] private GameObject _signInWindow;
        [SerializeField] private GameObject _registerWindow;
        [SerializeField] private GameObject _passwordHintWindow;
        [SerializeField] private GameObject _passwordResetPanel;
        [SerializeField] private GameObject _ageVerificationPanel;

        [Header("Input Fields")]
        [SerializeField] private TMP_InputField _logInUsernameInputField;
        [SerializeField] private TMP_InputField _logInPasswordInputField;
        [SerializeField] private Toggle _logInPasswordVisibilityToggle;
        [SerializeField] private TMP_InputField _registerUsernameInputField;
        [SerializeField] private TMP_InputField _registerPasswordInputField;
        [SerializeField] private Toggle _registerPasswordVisibilityToggle;
        [SerializeField] private TMP_InputField _registerPassword2InputField;
        [SerializeField] private Toggle _registerPassword2VisibilityToggle;
        [SerializeField] private Toggle _privacyPolicyAuthToggle;
        [SerializeField] private Toggle _registerAgeVerificationCheckToggle;
        [SerializeField] private Toggle _registerAgeVerificationToggle;
        [SerializeField] private Toggle _registerParentalAuthToggle;
        [SerializeField] private Toggle _informationPolicyAuthToggle;
        [SerializeField] private ToggleGroup _ageAuthToggleGroup;
        [SerializeField] private TMP_InputField _registerPasswordHintInputField;
        [SerializeField] private TMP_InputField _registerPasswordHintAnswerInputField;

        [Header("Input Fields Errors")]
        [SerializeField] private Image _logInUsernameInputFieldError;
        [SerializeField] private Image _logInPasswordInputFieldError;
        [SerializeField] private Image _registerUsernameInputFieldError;
        [SerializeField] private Image _registerPasswordInputFieldError;
        [SerializeField] private Image _registerPassword2InputFieldError;
        [SerializeField] private Image _privacyPolicyToggleError;
        [SerializeField] private Image _registerAgeVerificationToggleError;
        [SerializeField] private Image _informationPolicyToggleError;

        [Header("Buttons")]
        [SerializeField] private Button _logInButton;
        [SerializeField] private Button _guestLogInButton;
        [SerializeField] private Button _forgotPasswordButton;
        [SerializeField] private Button _registerButton;
        [SerializeField] private Button _backButton;
        [SerializeField] private Button _backButton2;
        [SerializeField] private Button _oldUserButton;
        [SerializeField] private Button _ageAuthButton;
        [SerializeField] private Button _skipHintButton;
        [SerializeField] private Button _setHintButton;
        [SerializeField] private Button _passwordResetExitButton;
        [SerializeField] private Button _ageVerificationExitButton;
        [SerializeField] private Button _passwordHintExitButton;
        [SerializeField] private Button _passwordHintConfirmExitButton;
        [SerializeField] private Button _passwordHintSkipExitButton;

        [Header("Version Toggle")]
        [SerializeField] private ToggleSwitchHandler _turboEducationToggle;
        [SerializeField] private ToggleSwitchHandler _autoLoginToggle;

        [Header("Navigation Buttons")]
        [SerializeField] private Button _returnToLogIn;
        [SerializeField] private Button _returnToMainMenuButton;
        [SerializeField] private Button _returnToSignInScreenButton;

        private VersionType _versionType = VersionType.None;

        private const string REGISTERING_SUCCESS_FI = "Rekisteröinti onnistui!";
        private const string REGISTERING_SUCCESS_EN = "Registration successful!";
        private const string ERROR_DEFAULT_FI = "Jotain meni pieleen!";
        private const string ERROR_DEFAULT_EN = "Something went wrong.";
        private const string ERROR_EMPTY_FIELD_FI = "Kentät eivät voi olla tyhjiä!";
        private const string ERROR_EMPTY_FIELD_EN = "The fields cannot be empty!";
        private const string ERROR_PASSWORD_MISMATCH_FI = "Salasanat eivät täsmää!";
        private const string ERROR_PASSWORD_MISMATCH_EN = "Passwords do not match!";
        private const string ERROR_USERNAME_TOO_SHORT_FI = "Käyttäjänimen täytyy olla vähintään 3 merkkiä pitkä!";
        private const string ERROR_USERNAME_TOO_SHORT_EN = "The username must be at least 3 characters long!";
        private const string ERROR_PASSWORD_TOO_SHORT_FI = "Salasanan täytyy olla vähintään 5 merkkiä pitkä!";
        private const string ERROR_PASSWORD_TOO_SHORT_EN = "The password must be at least 5 characters long!";
        private const string ERROR_PRIVACY_CONCENT_NOT_GRANTED_FI = "Et ole hyväksynyt tietosuojaselostetta.";
        private const string ERROR_PRIVACY_CONCENT_NOT_GRANTED_EN = "You have not accepted the privacy policy.";
        private const string ERROR_AGE_CONSENT_NOT_GRANTED_FI = "Et ole vahvistanut olevasi yli 13-vuotias tai että sinulla on huoltajan lupa pelata peliä";
        private const string ERROR_AGE_CONSENT_NOT_GRANTED_EN = "You have not confirmed that you are over 13 years of age or that you have a guardian's permission to play the game";
        private const string ERROR_INFORMATION_CONCENT_NOT_GRANTED_FI = "Et ole antanut lupaa tietojen käyttää pelin hallinnoinnissa.";
        private const string ERROR_INFORMATION_CONCENT_NOT_GRANTED_EN = "You have not granted permission to use the data for game management.";
        private const string ERROR400_FI = "Validointivirhe!";
        private const string ERROR400_EN = "Validation error!";
        private const string ERROR401_FI = "Virheellinen käyttäjänimi tai salasana!";
        private const string ERROR401_EN = "Invalid username or password!";
        private const string ERROR409_FI = "Käyttäjätili on jo olemassa!";
        private const string ERROR409_EN = "The user account already exists!";
        private const string ERROR500_FI = "Serverivirhe!";
        private const string ERROR500_EN = "Server error!";


        private static string REGISTERING_SUCCESS
        {
            get
            {
                if (SettingsCarrier.Instance.Language is SettingsCarrier.LanguageType.Finnish) return REGISTERING_SUCCESS_FI;
                else if (SettingsCarrier.Instance.Language is SettingsCarrier.LanguageType.English) return REGISTERING_SUCCESS_EN;
                else return REGISTERING_SUCCESS_FI;
            }
        }
        private static string ERROR_DEFAULT
        {
            get
            {
                if (SettingsCarrier.Instance.Language == SettingsCarrier.LanguageType.Finnish) return ERROR_DEFAULT_FI;
                else if (SettingsCarrier.Instance.Language == SettingsCarrier.LanguageType.English) return ERROR_DEFAULT_EN;
                else return ERROR_DEFAULT_FI;
            }
        }

        private static string ERROR_EMPTY_FIELD
        {
            get
            {
                if (SettingsCarrier.Instance.Language == SettingsCarrier.LanguageType.Finnish) return ERROR_EMPTY_FIELD_FI;
                else if (SettingsCarrier.Instance.Language == SettingsCarrier.LanguageType.English) return ERROR_EMPTY_FIELD_EN;
                else return ERROR_EMPTY_FIELD_FI;
            }
        }

        private static string ERROR_PASSWORD_MISMATCH
        {
            get
            {
                if (SettingsCarrier.Instance.Language == SettingsCarrier.LanguageType.Finnish) return ERROR_PASSWORD_MISMATCH_FI;
                else if (SettingsCarrier.Instance.Language == SettingsCarrier.LanguageType.English) return ERROR_PASSWORD_MISMATCH_EN;
                else return ERROR_PASSWORD_MISMATCH_FI;
            }
        }

        private static string ERROR_USERNAME_TOO_SHORT
        {
            get
            {
                if (SettingsCarrier.Instance.Language == SettingsCarrier.LanguageType.Finnish) return ERROR_USERNAME_TOO_SHORT_FI;
                else if (SettingsCarrier.Instance.Language == SettingsCarrier.LanguageType.English) return ERROR_USERNAME_TOO_SHORT_EN;
                else return ERROR_USERNAME_TOO_SHORT_FI;
            }
        }

        private static string ERROR_PASSWORD_TOO_SHORT
        {
            get
            {
                if (SettingsCarrier.Instance.Language == SettingsCarrier.LanguageType.Finnish) return ERROR_PASSWORD_TOO_SHORT_FI;
                else if (SettingsCarrier.Instance.Language == SettingsCarrier.LanguageType.English) return ERROR_PASSWORD_TOO_SHORT_EN;
                else return ERROR_PASSWORD_TOO_SHORT_FI;
            }
        }

        private static string ERROR_PRIVACY_CONCENT_NOT_GRANTED
        {
            get
            {
                if (SettingsCarrier.Instance.Language == SettingsCarrier.LanguageType.Finnish) return ERROR_PRIVACY_CONCENT_NOT_GRANTED_FI;
                else if (SettingsCarrier.Instance.Language == SettingsCarrier.LanguageType.English) return ERROR_PRIVACY_CONCENT_NOT_GRANTED_EN;
                else return ERROR_PRIVACY_CONCENT_NOT_GRANTED_FI;
            }
        }

        private static string ERROR_AGE_CONSENT_NOT_GRANTED
        {
            get
            {
                if (SettingsCarrier.Instance.Language == SettingsCarrier.LanguageType.Finnish) return ERROR_AGE_CONSENT_NOT_GRANTED_FI;
                else if (SettingsCarrier.Instance.Language == SettingsCarrier.LanguageType.English) return ERROR_AGE_CONSENT_NOT_GRANTED_EN;
                else return ERROR_AGE_CONSENT_NOT_GRANTED_FI;
            }
        }

        private static string ERROR_INFORMATION_CONCENT_NOT_GRANTED
        {
            get
            {
                if (SettingsCarrier.Instance.Language == SettingsCarrier.LanguageType.Finnish) return ERROR_INFORMATION_CONCENT_NOT_GRANTED_FI;
                else if (SettingsCarrier.Instance.Language == SettingsCarrier.LanguageType.English) return ERROR_INFORMATION_CONCENT_NOT_GRANTED_EN;
                else return ERROR_INFORMATION_CONCENT_NOT_GRANTED_FI;
            }
        }

        private static string ERROR400
        {
            get
            {
                if (SettingsCarrier.Instance.Language == SettingsCarrier.LanguageType.Finnish) return ERROR400_FI;
                else if (SettingsCarrier.Instance.Language == SettingsCarrier.LanguageType.English) return ERROR400_EN;
                else return ERROR400_FI;
            }
        }

        private static string ERROR401
        {
            get
            {
                if (SettingsCarrier.Instance.Language == SettingsCarrier.LanguageType.Finnish) return ERROR401_FI;
                else if (SettingsCarrier.Instance.Language == SettingsCarrier.LanguageType.English) return ERROR401_EN;
                else return ERROR401_FI;
            }
        }

        private static string ERROR409
        {
            get
            {
                if (SettingsCarrier.Instance.Language == SettingsCarrier.LanguageType.Finnish) return ERROR409_FI;
                else if (SettingsCarrier.Instance.Language == SettingsCarrier.LanguageType.English) return ERROR409_EN;
                else return ERROR409_FI;
            }
        }

        private static string ERROR500
        {
            get
            {
                if (SettingsCarrier.Instance.Language == SettingsCarrier.LanguageType.Finnish) return ERROR500_FI;
                else if (SettingsCarrier.Instance.Language == SettingsCarrier.LanguageType.English) return ERROR500_EN;
                else return ERROR500_FI;
            }
        }

        private void OnEnable()
        {
            Reset();
            _signInWindow.SetActive(true);
            _registerWindow.SetActive(false);
            OverlayPanelCheck.Instance?.ToggleOverlay(false);
            if (ServerManager.Instance.Player == null)
            {
                _backButton.gameObject.SetActive(false);
            }
            else
            {
                _backButton.gameObject.SetActive(true);
            }
            _backButton2.gameObject.SetActive(true);
            if (SceneManager.GetActiveScene().buildIndex == 0)
            {
                _backButton.onClick.RemoveAllListeners();
                _backButton.onClick.AddListener(() => Debug.Log("ReturnToMainMenu"));
            }
            _autoLoginToggle.SetState(PlayerPrefs.GetInt("AutomaticLogin", 0) != 0);
            _turboEducationToggle.SetState(GameConfig.Get().GameVersionType is VersionType.TurboEducation);

            /*if (GameConfig.Get().GameVersionType is VersionType.Standard or VersionType.None)
            {
                SetVersionState(false);
            }
            else if(GameConfig.Get().GameVersionType is VersionType.Education)
            {
                SetVersionState(true);
            }*/
            _logInPasswordVisibilityToggle.onValueChanged.AddListener((value) => SetPasswordVisibilityState(_logInPasswordInputField, value));
            _logInButton.onClick.AddListener(() => LogIn());
            _registerPasswordVisibilityToggle.onValueChanged.AddListener((value) => SetPasswordVisibilityState(_registerPasswordInputField, value));
            _registerPassword2VisibilityToggle.onValueChanged.AddListener((value) => SetPasswordVisibilityState(_registerPassword2InputField, value));
            _registerButton.onClick.AddListener(() => OpenRegister());
            _guestLogInButton.onClick.AddListener(GuestLogin);
            _forgotPasswordButton.onClick.AddListener(OpenPasswordHintPanel);
            _returnToSignInScreenButton.onClick.AddListener(() => CloseRegister());
            _setHintButton.onClick.AddListener(() => Register(_registerPasswordHintInputField.text, _registerPasswordHintAnswerInputField.text));
            _backButton2.onClick.AddListener(() => _registerWindow.SetActive(false));
            _passwordResetExitButton.onClick.AddListener(ClosePasswordResetPanel);
            _ageVerificationExitButton.onClick.AddListener(CloseAgeVerificationPanel);
            _oldUserButton.onClick.AddListener(SwitchToOldUser);
            _ageAuthButton.onClick.AddListener(OpenAgeVerificationPanel);
            _passwordHintExitButton.onClick.AddListener(ClosePasswordHintPanel);
            _passwordHintConfirmExitButton.onClick.AddListener(ClosePasswordHintPanel);
            _passwordHintSkipExitButton.onClick.AddListener(ClosePasswordHintPanel);
            _registerPasswordHintAnswerInputField.onValueChanged.AddListener((value) => CheckHintValidity());
            _registerPasswordHintInputField.onValueChanged.AddListener((value) => CheckHintValidity());
            _autoLoginToggle.OnToggleStateChanged += SetVersionState;
            _turboEducationToggle.OnToggleStateChanged += SetTurboState;
            _logInUsernameInputField.text = PlayerPrefs.GetString("userName", string.Empty);
        }

       

        private void OnDisable()
        {
            _autoLoginToggle.OnToggleStateChanged -= SetVersionState;
            _turboEducationToggle.OnToggleStateChanged -= SetTurboState;
            _logInPasswordVisibilityToggle.onValueChanged.RemoveListener((value) => SetPasswordVisibilityState(_logInPasswordInputField, value));
            _registerPasswordVisibilityToggle.onValueChanged.RemoveListener((value) => SetPasswordVisibilityState(_registerPasswordInputField, value));
            _registerPassword2VisibilityToggle.onValueChanged.RemoveListener((value) => SetPasswordVisibilityState(_registerPassword2InputField, value));
            _registerButton.onClick.RemoveListener(OpenRegister);
            _logInButton.onClick.RemoveListener(LogIn);
            _oldUserButton.onClick.RemoveListener(SwitchToOldUser);
            _returnToSignInScreenButton.onClick.RemoveListener(CloseRegister);
            _ageAuthButton.onClick.RemoveListener(OpenAgeVerificationPanel);
            _setHintButton.onClick.RemoveListener(() => Register(_registerPasswordHintInputField.text, _registerPasswordHintAnswerInputField.text));
            _skipHintButton.onClick.RemoveListener(() => Register());
            _registerPasswordHintAnswerInputField.onValueChanged.RemoveListener((value) => CheckHintValidity());
            _registerPasswordHintInputField.onValueChanged.RemoveListener((value) => CheckHintValidity());
        }

        /// <summary>
        /// Logs the user in.
        /// </summary>
        public void LogIn()
        {
            ClearMessage();

            if (_logInUsernameInputField.text == string.Empty || _logInPasswordInputField.text == string.Empty)
            {
                ShowMessage(ERROR_EMPTY_FIELD, InfoLevel.Error);
                if (_logInUsernameInputField.text == string.Empty) _logInUsernameInputFieldError.gameObject.SetActive(true);
                else _logInPasswordInputFieldError.gameObject.SetActive(true);
                return;
            }
            ServerLogIn(_logInUsernameInputField.text, _logInPasswordInputField.text);
        }

        private void ServerLogIn(string username, string password) {
            string body = "{\"username\":\"" + username + "\",\"password\":\"" + password + "\"}";

            StartCoroutine(WebRequests.Post(ServerManager.SERVERADDRESS + "auth/signIn", body, null, request =>
            {
                if (request.result != UnityWebRequest.Result.Success)
                {
                    string errorString = string.Empty;

                    switch (request.responseCode)
                    {
                        default:
                            errorString = ERROR_DEFAULT;
                            break;
                        case 400:
                            errorString = ERROR400;
                            _logInUsernameInputFieldError.gameObject.SetActive(true);
                            _logInPasswordInputFieldError.gameObject.SetActive(true);
                            break;
                        case 401:
                            errorString = ERROR401;
                            break;
                        case 500:
                            errorString = ERROR500;
                            break;
                    }

                    ShowMessage(errorString, InfoLevel.Error);

                }
                else
                {
                // Parses user info and sends it to ServerManager
                Debug.Log("Log in successful!");
                    JObject result = JObject.Parse(request.downloadHandler.text);
                    Debug.Log(request.downloadHandler.text);
                    if(ServerManager.Instance.isLoggedIn) ServerManager.Instance.LogOut();
                    ServerManager.Instance.SetProfileValues(result, username);
                    if(GameConfig.Get().GameVersionType is VersionType.Standard or VersionType.None) GameConfig.Get().GameVersionType = VersionType.Education;
                    if (_autoLoginToggle.IsOn)
                    {
                        PlayerPrefs.SetInt("AutomaticLogin", 1);
                    }
                    else
                    {
                        PlayerPrefs.SetInt("AutomaticLogin", 0);
                    }
                    _returnToMainMenuButton.onClick.Invoke();
                }

                _logInButton.interactable = true;
            }));
        }
        public void Register(string passwordHint = null, string answer = null)
        {
            _passwordHintWindow.SetActive(false);
            ClearMessage();

            string username = _registerUsernameInputField.text;
            string password1 = _registerPasswordInputField.text;
            string password2 = _registerPassword2InputField.text;

            // Checks empty fields and password requirements
            if (_registerUsernameInputField.text == string.Empty || _registerPasswordInputField.text == string.Empty || _registerPassword2InputField.text == string.Empty)
            {
                ShowMessage(ERROR_EMPTY_FIELD, InfoLevel.Error);
                if (_registerUsernameInputField.text == string.Empty) _registerUsernameInputFieldError.gameObject.SetActive(true);
                else if(_registerPasswordInputField.text == string.Empty) _registerPasswordInputFieldError.gameObject.SetActive(true);
                else if(_registerPassword2InputField.text == string.Empty) _registerPassword2InputFieldError.gameObject.SetActive(true);
                return;
            }

            if (password1 != password2)
            {
                ShowMessage(ERROR_PASSWORD_MISMATCH, InfoLevel.Error);
                _registerPassword2InputFieldError.gameObject.SetActive(true);
                return;
            }

            if (password1.Length < _passwordMinLength)
            {
                ShowMessage(ERROR_PASSWORD_TOO_SHORT, InfoLevel.Error);
                _registerPasswordInputFieldError.gameObject.SetActive(true);
                return;
            }

            if (username.Length < _userNameMinLength)
            {
                ShowMessage(ERROR_USERNAME_TOO_SHORT, InfoLevel.Error);
                _registerUsernameInputFieldError.gameObject.SetActive(true);
                return;
            }

            if (!_registerAgeVerificationToggle.isOn || !_registerParentalAuthToggle.isOn)
            {
                ShowMessage(ERROR_AGE_CONSENT_NOT_GRANTED, InfoLevel.Error);
                _registerAgeVerificationToggleError.gameObject.SetActive(true);
                return;
            }

            if (!_privacyPolicyAuthToggle.isOn)
            {
                ShowMessage(ERROR_PRIVACY_CONCENT_NOT_GRANTED, InfoLevel.Error);
                _privacyPolicyToggleError.gameObject.SetActive(true);
                return;
            }

            if (!_informationPolicyAuthToggle.isOn)
            {
                ShowMessage(ERROR_INFORMATION_CONCENT_NOT_GRANTED, InfoLevel.Error);
                _informationPolicyToggleError.gameObject.SetActive(true);
                return;
            }

            string body;

            if (passwordHint != null || answer != null)
            {
                body = @$"{{""username"":""{_registerUsernameInputField.text}"",
                            ""password"":""{_registerPasswordInputField.text}"",
                            ""securityQuestion"":""{passwordHint}"",
                            ""securityAnswer"":""{answer}"",
                            ""environment"": 0,
                            ""Player"":{{""name"":""{username}"",
                            ""backpackCapacity"":{255},
                            ""uniqueIdentifier"":""{username}"",
                            ""environment"": 0,
                            ""above13"":{_registerAgeVerificationToggle.isOn.ToString().ToLower()},
                            ""parentalAuth"":{_registerParentalAuthToggle.isOn.ToString().ToLower()}}}}}";
            }
            else
            {
                body = @$"{{""username"":""{_registerUsernameInputField.text}"",
                            ""password"":""{_registerPasswordInputField.text}"",
                            ""environment"": 0,
                            ""Player"":{{""name"":""{username}"",
                            ""backpackCapacity"":{255},
                            ""uniqueIdentifier"":""{username}"",
                            ""environment"": 0,
                            ""above13"":{_registerAgeVerificationToggle.isOn.ToString().ToLower()},
                            ""parentalAuth"":{_registerParentalAuthToggle.isOn.ToString().ToLower()}}}}}";
            }

            Debug.LogWarning(body);

            StartCoroutine(WebRequests.Post(ServerManager.SERVERADDRESS + "profile", body, null, request =>
            {
                if (request.result != UnityWebRequest.Result.Success)
                {
                    string errorString = string.Empty;

                    switch (request.responseCode)
                    {
                        default:
                            errorString = ERROR_DEFAULT;
                            break;
                        case 409:
                            errorString = ERROR409;
                            _registerUsernameInputFieldError.gameObject.SetActive(true);
                            break;
                        case 500:
                            errorString = ERROR500;
                            break;
                    }

                    ShowMessage(errorString, InfoLevel.Error);
                }
                else
                {
                    Debug.Log("Registering successful!");
                    string username = _registerUsernameInputField.text;
                    string password = _registerPasswordInputField.text;
                    _returnToSignInScreenButton.onClick.Invoke();
                    ShowMessage(REGISTERING_SUCCESS, InfoLevel.Info);
                    JObject result = JObject.Parse(request.downloadHandler.text);
                    //Debug.Log(request.downloadHandler.text);
                    if (ServerManager.Instance.isLoggedIn) ServerManager.Instance.LogOut();
                    ServerLogIn(username, password);
                }

                _registerButton.interactable = true;
            }));
        }

        private void OpenRegister()
        {
            _registerWindow.SetActive(true);
            _signInWindow.SetActive(false);
            Reset();
        }

        private void CloseRegister()
        {
            _registerWindow.SetActive(false);
            _signInWindow.SetActive(true);
            Reset();
        }
        public void Reset()
        {
            Debug.Log("resetting");

            ClearMessage();

            ResetAllFields();
        }

        private void ClosePasswordResetPanel()
        {
            _passwordResetPanel.SetActive(false);
        }
        private void CloseAgeVerificationPanel()
        {
            _ageVerificationPanel.SetActive(false);
        }
        private void OpenAgeVerificationPanel()
        {   
            _ageVerificationPanel.SetActive(true);
        }
        private void SwitchToOldUser()
        {
            _signInWindow.SetActive(true);
            _registerWindow.SetActive(false);
            Reset();
        }

        private void ClosePasswordHintPanel()
        {
            _passwordHintWindow.SetActive(false);
        }
        private void OpenPasswordHintPanel()
        {
            ClearMessage();

            string username = _registerUsernameInputField.text;
            string password1 = _registerPasswordInputField.text;
            string password2 = _registerPassword2InputField.text;

            // Checks empty fields and password requirements
            if (_registerUsernameInputField.text == string.Empty || _registerPasswordInputField.text == string.Empty || _registerPassword2InputField.text == string.Empty)
            {
                ShowMessage(ERROR_EMPTY_FIELD, InfoLevel.Error);
                if (_registerUsernameInputField.text == string.Empty) _registerUsernameInputFieldError.gameObject.SetActive(true);
                else if(_registerPasswordInputField.text == string.Empty) _registerPasswordInputFieldError.gameObject.SetActive(true);
                else if(_registerPassword2InputField.text == string.Empty) _registerPassword2InputFieldError.gameObject.SetActive(true);
                return;
            }

            if (password1 != password2)
            {
                ShowMessage(ERROR_PASSWORD_MISMATCH, InfoLevel.Error);
                _registerPassword2InputFieldError.gameObject.SetActive(true);
                return;
            }

            if (password1.Length < _passwordMinLength)
            {
                ShowMessage(ERROR_PASSWORD_TOO_SHORT, InfoLevel.Error);
                _registerPasswordInputFieldError.gameObject.SetActive(true);
                return;
            }

            if (username.Length < _userNameMinLength)
            {
                ShowMessage(ERROR_USERNAME_TOO_SHORT, InfoLevel.Error);
                _registerUsernameInputFieldError.gameObject.SetActive(true);
                return;
            }

            if (!_registerAgeVerificationToggle.isOn || !_registerParentalAuthToggle.isOn)
            {
                ShowMessage(ERROR_AGE_CONSENT_NOT_GRANTED, InfoLevel.Error);
                _registerAgeVerificationToggleError.gameObject.SetActive(true);
                return;
            }

            if (!_privacyPolicyAuthToggle.isOn)
            {
                ShowMessage(ERROR_PRIVACY_CONCENT_NOT_GRANTED, InfoLevel.Error);
                _privacyPolicyToggleError.gameObject.SetActive(true);
                return;
            }

            if (!_informationPolicyAuthToggle.isOn)
            {
                ShowMessage(ERROR_INFORMATION_CONCENT_NOT_GRANTED, InfoLevel.Error);
                _informationPolicyToggleError.gameObject.SetActive(true);
                return;
            }

            _passwordHintWindow.SetActive(true);
            _registerPasswordHintAnswerInputField.text = string.Empty;
            _registerPasswordHintInputField.text = string.Empty;
        }

        public void GuestLogin()
        {
            string body = "";

            StartCoroutine(WebRequests.Post(ServerManager.SERVERADDRESS + "profile/guest", body, null, request =>
            {
                if (request.result != UnityWebRequest.Result.Success)
                {
                    string errorString = string.Empty;

                    switch (request.responseCode)
                    {
                        default:
                            errorString = ERROR_DEFAULT;
                            break;
                        case 409:
                            errorString = ERROR409;
                            _registerUsernameInputFieldError.gameObject.SetActive(true);
                            break;
                        case 500:
                            errorString = ERROR500;
                            break;
                    }

                    ShowMessage(errorString, InfoLevel.Error);
                }
                else
                {
                    Debug.Log("Registering successful!");
                    JObject result = JObject.Parse(request.downloadHandler.text);;
                    if (ServerManager.Instance.isLoggedIn) ServerManager.Instance.LogOut();
                    ServerManager.Instance.SetProfileValues(result, string.Empty);
                    GameConfig.Get().GameVersionType = VersionType.Education;
                    PlayerPrefs.SetInt("AutomaticLogin", 1);
                    _returnToMainMenuButton.onClick.Invoke();
                }
            }));
        }

        private void ShowMessage(string message, InfoLevel level)
        {
            OverlayPanelCheck.ActivateInfoPopup(level, message);
        }

        private void ResetAllFields()
        {
            _logInUsernameInputField.text = string.Empty;
            _logInPasswordInputField.text = string.Empty;
            _registerUsernameInputField.text = string.Empty;
            _registerPasswordInputField.text = string.Empty;
            _registerPassword2InputField.text = string.Empty;
            _registerPasswordHintInputField.text = string.Empty;
            _registerPasswordHintAnswerInputField.text = string.Empty;


            _logInPasswordVisibilityToggle.isOn = false;
            _registerPasswordVisibilityToggle.isOn = false;
            _registerPassword2VisibilityToggle.isOn = false;
            _privacyPolicyAuthToggle.isOn = false;
            _registerAgeVerificationCheckToggle.isOn = false;
            _registerAgeVerificationToggle.isOn = false;
            _registerParentalAuthToggle.isOn = false;
            _informationPolicyAuthToggle.isOn = false;
        }

        private void ClearMessage()
        {
            _logInUsernameInputFieldError.gameObject.SetActive(false);
            _logInPasswordInputFieldError.gameObject.SetActive(false);
            _registerUsernameInputFieldError.gameObject.SetActive(false);
            _registerPasswordInputFieldError.gameObject.SetActive(false);
            _registerPassword2InputFieldError.gameObject.SetActive(false);
            _registerAgeVerificationToggleError.gameObject.SetActive(false);
        }

        public void CheckToggle()
        {
            if (_ageAuthToggleGroup.AnyTogglesOn())
            {
                _ageAuthButton.interactable = true;
                _registerAgeVerificationCheckToggle.isOn = true;

            }
            else
            {
                _ageAuthButton.interactable = false;
                _registerAgeVerificationCheckToggle.isOn = false;
            }
        }
        private void ReturnToLogIn()
        {
            _returnToLogIn.onClick?.Invoke();
        }
        private void SetVersionState(bool value)
        {
            if (value)
            {
                //PlayerPrefs.SetInt("AutomaticLogin", 1);
                _autoLoginToggle.SetState(value);
            }
            else
            {
                //PlayerPrefs.SetInt("AutomaticLogin", 0);
                _autoLoginToggle.SetState(value);
            }
        }

        private void CheckHintValidity()
        {
            if (!string.IsNullOrWhiteSpace(_registerPasswordHintAnswerInputField.text) && !string.IsNullOrWhiteSpace(_registerPasswordHintInputField.text))
            {
                _setHintButton.interactable = true;
            }
            else
            {
                _setHintButton.interactable = false;
            }
        }

        private void SetPasswordVisibilityState(TMP_InputField passwordInputField, bool value)
        {
            if(value)
                passwordInputField.contentType = TMP_InputField.ContentType.Standard;
            else
                passwordInputField.contentType = TMP_InputField.ContentType.Password;

            passwordInputField.ForceLabelUpdate();
        }

        private void SetTurboState(bool value)
        {
            if (value)
            {
                //PlayerPrefs.SetInt("AutomaticLogin", 1);
                _turboEducationToggle.SetState(value);
                GameConfig.Get().GameVersionType = VersionType.TurboEducation;
            }
            else
            {
                //PlayerPrefs.SetInt("AutomaticLogin", 0);
                _turboEducationToggle.SetState(value);
                GameConfig.Get().GameVersionType = VersionType.Education;

            }
        }
    }
}
