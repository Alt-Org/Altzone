using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Altzone.Scripts.Battle.Photon;
using Altzone.Scripts.Language;
using Altzone.Scripts.Lobby;
using Altzone.Scripts.Lobby.Wrappers;
using Altzone.Scripts.MQTT;
using MenuUi.Scripts.Window;
using MenuUI.Scripts;
using Prg.Scripts.Common.PubSub;
using TMPro;
using UnityEngine;
using Random = UnityEngine.Random;

namespace MenuUi.Scripts.Lobby.InRoom
{
    /// <summary>Presentation, start, timeout and leave behavior for the custom-room panel.</summary>
    public class CustomRoomController : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI _title;
        [SerializeField] private TextMeshProUGUI _gameType;
        [SerializeField] private TextLanguageSelectorCaller _conflictText;
        [SerializeField] private List<Conflicts> _conflicts;
        [SerializeField] private UnityEngine.UI.Button _startGameButton;
        [SerializeField] private UnityEngine.UI.Button _backButton;
        [SerializeField] private AttentionSpanHandler _readyPanel;
        [SerializeField] private UnityEngine.UI.Button _inviteButtonTemplate;
        [SerializeField] private InRoomInviteSelectorPanel _inviteSelectorPanel;

        private const float CustomRoomTimeoutSeconds = 300f;
        private bool _leavingRoom;
        private bool _inviteRequestInFlight;
        private UnityEngine.UI.Button _serverInviteButton;
        private Transform _inviteSelectorOriginalParent;
        public static event Action OnLeaveRoom;

        private void Awake()
        {
            if (_startGameButton != null) _startGameButton.onClick.AddListener(StartPlaying);
            if (_backButton != null) _backButton.onClick.AddListener(OnBackButtonPressed);
        }

        private void OnEnable()
        {
            _leavingRoom = false;
            InRoomPlayerSlot.OnActivateReadyPanel += OpenReadyPanel;
            if (LobbyManager.IsServerCustomMatchmakingActive) SetupServerInviteControls();
            else RestoreInviteSelectorParent();
            if (_startGameButton != null) _startGameButton.interactable = !LobbyManager.IsServerCustomMatchmakingActive;
            if (_title != null || _gameType != null) StartCoroutine(SetRoomTitle());
            if (_conflictText != null && !LobbyManager.IsServerCustomMatchmakingActive) StartCoroutine(CycleConflicts());
            StartCoroutine(CustomRoomTimeoutRoutine());
        }

        private void OnDisable()
        {
            InRoomPlayerSlot.OnActivateReadyPanel -= OpenReadyPanel;
            StopAllCoroutines();
            if (_inviteSelectorPanel != null) _inviteSelectorPanel.HideSilently();
            RestoreInviteSelectorParent();
            if (_serverInviteButton != null)
            {
                Destroy(_serverInviteButton.gameObject);
                _serverInviteButton = null;
            }
        }

        private void OnDestroy()
        {
            if (_startGameButton != null) _startGameButton.onClick.RemoveListener(StartPlaying);
            if (_backButton != null) _backButton.onClick.RemoveListener(OnBackButtonPressed);
        }

        private void StartPlaying()
        {
            if (LobbyManager.IsServerCustomMatchmakingActive) return;
            if (!PhotonRealtimeClient.InRoom || !PhotonRealtimeClient.LocalLobbyPlayer.IsMasterClient) return;
            if (_startGameButton != null) _startGameButton.interactable = false;
            this.Publish(new LobbyManager.StartPlayingEvent());
        }

        private void OpenReadyPanel()
        {
            if (_readyPanel != null) _readyPanel.OpenPanel();
        }

        private void SetupServerInviteControls()
        {
            MQTTMatchRoomData room = LobbyManager.CurrentServerMatchmakingRoom;
            string localPlayerId = ServerManager.Instance?.Player?._id;
            bool isOwner = room != null && room.ownerPlayerId == localPlayerId;
            if (!isOwner || _inviteButtonTemplate == null || _inviteSelectorPanel == null) return;

            if (_inviteSelectorOriginalParent == null)
                _inviteSelectorOriginalParent = _inviteSelectorPanel.transform.parent;
            _inviteSelectorPanel.transform.SetParent(transform, false);

            if (_serverInviteButton == null)
            {
                GameObject inviteButtonObject = Instantiate(_inviteButtonTemplate.gameObject, transform, false);
                inviteButtonObject.name = "ServerCustomInviteButton";
                _serverInviteButton = inviteButtonObject.GetComponent<UnityEngine.UI.Button>();
                RectTransform rect = inviteButtonObject.transform as RectTransform;
                if (rect != null)
                {
                    // Keep the invite control in the header so it doesn't cover
                    // the first row of player slots in four-player rooms.
                    rect.anchorMin = new Vector2(0.02f, 0.82f);
                    rect.anchorMax = new Vector2(0.42f, 0.90f);
                    rect.anchoredPosition = Vector2.zero;
                    rect.sizeDelta = Vector2.zero;
                }

                TMPro.TMP_Text buttonText = inviteButtonObject.GetComponentInChildren<TMPro.TMP_Text>(true);
                if (buttonText != null)
                    buttonText.text = SettingsCarrier.Instance.Language == SettingsCarrier.LanguageType.Finnish
                        ? "Kutsu ystävä"
                        : "Invite friend";

                _serverInviteButton.onClick.RemoveAllListeners();
                _serverInviteButton.onClick.AddListener(OnInviteFriendPressed);
            }

            int capacity = Mathf.Max(2, room.teamSize * 2);
            int occupied = (room.players?.Count ?? 0) + (room.bots?.Count ?? 0);
            _serverInviteButton.interactable = occupied < capacity;
        }

        private void RestoreInviteSelectorParent()
        {
            if (_inviteSelectorPanel != null && _inviteSelectorOriginalParent != null)
                _inviteSelectorPanel.transform.SetParent(_inviteSelectorOriginalParent, false);
        }

        private void OnInviteFriendPressed()
        {
            if (LobbyManager.IsServerCustomMatchmakingActive && !_inviteRequestInFlight)
                StartCoroutine(InviteFriendRoutine());
        }

        private IEnumerator InviteFriendRoutine()
        {
            if (ServerManager.Instance == null || _inviteSelectorPanel == null || _serverInviteButton == null) yield break;
            MQTTMatchRoomData room = LobbyManager.CurrentServerMatchmakingRoom;
            if (room == null || room.ownerPlayerId != ServerManager.Instance?.Player?._id) yield break;

            int capacity = Mathf.Max(2, room.teamSize * 2);
            int occupied = (room.players?.Count ?? 0) + (room.bots?.Count ?? 0);
            if (occupied >= capacity)
            {
                OverlayPanelCheck.ActivateInfoPopup(InfoLevel.Warning, "Huone on täynnä.");
                yield break;
            }

            List<ServerOnlinePlayer> onlinePlayers = null;
            List<ServerFriendPlayer> friends = null;
            yield return StartCoroutine(ServerManager.Instance.GetOnlinePlayersFromServer(players => onlinePlayers = players));
            yield return StartCoroutine(ServerManager.Instance.GetFriendlist(friendList => friends = friendList));

            HashSet<string> friendIds = new HashSet<string>(
                friends?.Where(friend => !string.IsNullOrWhiteSpace(friend?._id)).Select(friend => friend._id)
                ?? Enumerable.Empty<string>(),
                StringComparer.Ordinal);
            HashSet<string> roomPlayerIds = new HashSet<string>(
                room.players?.Where(player => !string.IsNullOrWhiteSpace(player?.playerId)).Select(player => player.playerId)
                ?? Enumerable.Empty<string>(),
                StringComparer.Ordinal);
            string localPlayerId = ServerManager.Instance.Player?._id;
            List<ServerOnlinePlayer> candidates = onlinePlayers?
                .Where(player => player != null
                    && !string.IsNullOrWhiteSpace(player._id)
                    && player._id != localPlayerId
                    && friendIds.Contains(player._id)
                    && !roomPlayerIds.Contains(player._id))
                .ToList() ?? new List<ServerOnlinePlayer>();

            if (candidates.Count == 0)
            {
                OverlayPanelCheck.ActivateInfoPopup(InfoLevel.Info, "Ei online olevia ystäviä kutsuttavaksi.");
                yield break;
            }

            _serverInviteButton.interactable = false;
            _inviteSelectorPanel.Show(
                candidates,
                selectedPlayer => StartCoroutine(SendCustomRoomInvite(selectedPlayer)),
                () =>
                {
                    if (_serverInviteButton != null && LobbyManager.IsServerCustomMatchmakingActive)
                        _serverInviteButton.interactable = true;
                });
        }

        private IEnumerator SendCustomRoomInvite(ServerOnlinePlayer invitedPlayer)
        {
            if (_inviteRequestInFlight || invitedPlayer == null || string.IsNullOrWhiteSpace(invitedPlayer._id)) yield break;

            _inviteRequestInFlight = true;
            if (_serverInviteButton != null) _serverInviteButton.interactable = false;
            bool sent = false;
            try
            {
                yield return StartCoroutine(ServerManager.Instance.MatchmakingSendInviteToPlayer(
                    invitedPlayer._id,
                    success => sent = success));
            }
            finally
            {
                _inviteRequestInFlight = false;
                if (_serverInviteButton != null) _serverInviteButton.interactable = true;
            }

            OverlayPanelCheck.ActivateInfoPopup(
                sent ? InfoLevel.Info : InfoLevel.Error,
                sent
                    ? $"Kutsu lähetetty pelaajalle {invitedPlayer.name}."
                    : "Kutsun lähetys epäonnistui. Yritä uudelleen.");
        }

        private IEnumerator CustomRoomTimeoutRoutine()
        {
            yield return new WaitUntil(() => PhotonRealtimeClient.InRoom || LobbyManager.IsServerCustomMatchmakingActive);
            bool serverRoom = LobbyManager.IsServerCustomMatchmakingActive;
            string roomId = serverRoom
                ? LobbyManager.CurrentServerMatchmakingRoom?.id
                : PhotonRealtimeClient.LobbyCurrentRoom.Name;
            yield return new WaitForSecondsRealtime(CustomRoomTimeoutSeconds);
            if (serverRoom)
            {
                if (!LobbyManager.IsServerCustomMatchmakingActive
                    || LobbyManager.CurrentServerMatchmakingRoom?.id != roomId) yield break;
                yield return GoBack();
                yield break;
            }
            if (!PhotonRealtimeClient.InRoom || PhotonRealtimeClient.LobbyCurrentRoom.Name != roomId) yield break;
            if (_startGameButton != null && !_startGameButton.interactable) yield break;
            yield return GoBack();
        }

        private void OnBackButtonPressed()
        {
            StartCoroutine(GoBack());
        }

        private IEnumerator GoBack()
        {
            if (_leavingRoom) yield break;
            if (LobbyManager.HasServerMatchAssignment) yield break;
            _leavingRoom = true;
            if (LobbyManager.IsServerCustomMatchmakingActive)
            {
                this.Publish(new LobbyManager.StopMatchmakingEvent(MatchmakingType.Custom, forceLeave: true));
                yield return new WaitUntil(() => !LobbyManager.IsServerMatchmakingActive);
                OnLeaveRoom?.Invoke();
                yield break;
            }
            if (PhotonRealtimeClient.InRoom) PhotonRealtimeClient.LeaveRoom();
            yield return new WaitUntil(() => !PhotonRealtimeClient.InRoom);
            OnLeaveRoom?.Invoke();
        }

        private IEnumerator SetRoomTitle()
        {
            if (LobbyManager.IsServerCustomMatchmakingActive)
            {
                MQTTMatchRoomData room = LobbyManager.CurrentServerMatchmakingRoom;
                if (_title != null) _title.text = "Custom room";
                if (_gameType != null) _gameType.text = ((GameType)room.gameType).GetString();
                yield break;
            }
            yield return new WaitUntil(() => PhotonRealtimeClient.InRoom);
            // Getting room name either from custom properties or from the room's name itself.
            string roomName = PhotonRealtimeClient.LobbyCurrentRoom.GetCustomProperty<string>(PhotonBattleRoom.VisibleRoomNameKey);
            bool testRoom = PhotonRealtimeClient.LobbyCurrentRoom.GetCustomProperty<bool>(PhotonLobbyRoom.TestModeKey);
            string gameType = ((GameType)PhotonRealtimeClient.LobbyCurrentRoom.GetCustomProperty<int>(PhotonBattleRoom.GameTypeKey)).GetString();
            if (string.IsNullOrEmpty(roomName)) roomName = PhotonRealtimeClient.LobbyCurrentRoom.Name;
            if (_title != null) _title.text = testRoom ? $"{roomName} (test)" : roomName;
            if (_gameType != null) _gameType.text = gameType;
        }

        private IEnumerator CycleConflicts()
        {
            if (_conflicts == null || _conflicts.Count == 0) yield break;
            yield return new WaitUntil(() => PhotonRealtimeClient.InRoom);
            while (PhotonRealtimeClient.InRoom)
            {
                int selectedConflict = Random.Range(0, _conflicts.Count);
                _conflictText.SetText(_conflicts[selectedConflict].ConlictText);
                yield return new WaitForSecondsRealtime(7);
            }
        }
    }
    [Serializable]
    public class Conflicts
    {
        [SerializeField, TextArea(1, 5)] private string _finnishConflictText;
        [SerializeField, TextArea(1, 5)] private string _englishConflictText;

        public string ConlictText
        {
            get
            {
                switch (SettingsCarrier.Instance.Language)
                {
                    case SettingsCarrier.LanguageType.Finnish: return _finnishConflictText;
                    case SettingsCarrier.LanguageType.English: return _englishConflictText;
                    default: return _finnishConflictText;
                }
            }
        }
    }
}
