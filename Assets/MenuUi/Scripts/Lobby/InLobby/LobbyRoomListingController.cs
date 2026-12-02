using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Altzone.Scripts;
using Altzone.Scripts.Battle.Photon;
using Altzone.Scripts.Common.Photon;
using Altzone.Scripts.Lobby;
using Altzone.Scripts.Lobby.Wrappers;
using Altzone.Scripts.MQTT;
using MenuUi.Scripts.Lobby.CreateRoom;
using MenuUi.Scripts.Signals;
using MenuUi.Scripts.Window;
using MenuUI.Scripts;
using Photon.Client;
using Prg.Scripts.Common.PubSub;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ReasonType = Altzone.Scripts.Lobby.LobbyManager.GetKickedEvent.ReasonType;

namespace MenuUi.Scripts.Lobby.InLobby
{
    /// <summary>
    /// Lists and joins server-backed custom rooms while coordinating the other matchmaking flows.
    /// </summary>
    public class LobbyRoomListingController : AltMonoBehaviour
    {
        [SerializeField] private RoomSearchPanelController _searchPanel;
        [SerializeField] private BattlePopupPanelManager _roomSwitcher;
        [SerializeField] private CreateRoomCustom _createRoomCustom;
        [SerializeField] private Button _createRoomFromMainMenuButton;
        [SerializeField] private GameObject _creatingRoomText;

        private PhotonRoomList _photonRoomList;
        private bool _createRoomRequestInFlight;
        private bool _serverCustomRoomRefreshInFlight;
        private List<MatchmakingRoomResponse> _serverCustomRooms = new();
        private Coroutine _serverCustomRoomRefreshHolder;

        private void Awake()
        {
            _photonRoomList = gameObject.GetOrAddComponent<PhotonRoomList>();
            WireCreateRoomButtonFallback();
            _createRoomCustom.CreateRoomButton.onClick.AddListener(OnCreateCustomRoomButtonClicked);
            _createRoomFromMainMenuButton.onClick.RemoveAllListeners();
            _createRoomFromMainMenuButton.onClick.AddListener(() => SignalBus.OnCustomRoomSettingsRequestedSignal());
            LobbyManager.OnKickedOutOfTheRoom += HandleKickedOutOfRoom;
        }

        public void OnEnable()
        {
            PhotonRealtimeClient.AddCallbackTarget(this);
            Debug.Log($"OnEnable {PhotonRealtimeClient.LobbyNetworkClientState}");
            if (PhotonRealtimeClient.InLobby)
            {
                UpdateStatus();
            }
            _photonRoomList.OnRoomsUpdated += UpdateStatus;
            if (LobbyManager.IsServerMatchmakingActive && _creatingRoomText != null && _creatingRoomText.activeSelf)
            {
                _creatingRoomText.SetActive(false);
            }
            LobbyManager.LobbyOnJoinedRoom += OnJoinedRoom;
            LobbyManager.OnMatchmakingRoomEntered += HandleMatchmakingRoomEntered;
            LobbyManager.LobbyOnJoinRoomFailed += OnJoinedRoomFailed;
            LobbyWindowNavigationHandler.OnLobbyWindowChangeRequest += SwitchToRoom;
            if (_serverCustomRoomRefreshHolder == null)
                _serverCustomRoomRefreshHolder = StartCoroutine(RefreshServerCustomRoomsLoop());
        }

        public void OnDisable()
        {
            PhotonRealtimeClient.RemoveCallbackTarget(this);
            _photonRoomList.OnRoomsUpdated -= UpdateStatus;
            LobbyManager.LobbyOnJoinedRoom -= OnJoinedRoom;
            LobbyManager.OnMatchmakingRoomEntered -= HandleMatchmakingRoomEntered;
            LobbyManager.LobbyOnJoinRoomFailed -= OnJoinedRoomFailed;
            LobbyWindowNavigationHandler.OnLobbyWindowChangeRequest -= SwitchToRoom;
            if (_serverCustomRoomRefreshHolder != null)
            {
                StopCoroutine(_serverCustomRoomRefreshHolder);
                _serverCustomRoomRefreshHolder = null;
            }
            _createRoomRequestInFlight = false;
        }

        private void OnDestroy()
        {
            LobbyManager.OnKickedOutOfTheRoom -= HandleKickedOutOfRoom;
            _createRoomCustom.CreateRoomButton.onClick.RemoveAllListeners();
            _createRoomFromMainMenuButton.onClick.RemoveAllListeners();
        }

        /// <summary>
        /// Coroutine to create a room after client is connected to lobby.
        /// </summary>
        /// <param name="matchmakingType">Game type of which room to create.</param>
        /// <param name="callback">Callback which is called after room is created.</param>
        /// <returns></returns>
        public IEnumerator StartCreatingRoom(MatchmakingType matchmakingType, GameType gameType, Action callback)
        {
            if (_createRoomRequestInFlight)
            {
                Debug.Log("StartCreatingRoom: room creation already in flight, ignoring duplicate request.");
                yield break;
            }

            _createRoomRequestInFlight = true;
            try
            {
                if (matchmakingType == MatchmakingType.Custom)
                {
                    if (!_createRoomCustom.IsCustomRoomOptionsReady) _createRoomCustom.InitializeCustomRoomOptions();
                    yield return StartCoroutine(CreateServerCustomRoom());
                    callback?.Invoke();
                    yield break;
                }

            if (!LobbyManager.IsServerMatchmakingActive)
            {
                _creatingRoomText.SetActive(true);
       
            }
            bool roomCreated = false;
            do
            {
                yield return null;
                if (PhotonRealtimeClient.InLobby)
                {
                    switch (matchmakingType)
                    {
                        case MatchmakingType.FriendLobby:
                            yield return CreateFriendLobbyRoom(gameType);
                            break;
                        case MatchmakingType.Clan2v2:
                            yield return CreateClan2v2Room(gameType);
                            break;
                        case MatchmakingType.Random2v2:
                            yield return CreateRandom2v2Room(gameType);
                            break;
                    }
                    roomCreated = true;
                }
            } while (!roomCreated);

            callback?.Invoke();
            }
            finally
            {
                _createRoomRequestInFlight = false;
            }
        }

        private IEnumerator CreateFriendLobbyRoom(GameType gameType)
        {
            if (ServerManager.Instance == null)
            {
                Debug.LogError("CreateFriendLobbyRoom: ServerManager is not available.");
                OverlayPanelCheck.ActivateInfoPopup(InfoLevel.Error, "Vakava virhe: palvelinyhteyttä ei ole alustettu. Käynnistä peli uudelleen.");
                yield break;
            }

            MatchmakingType targetMatchmakingType = InLobbyController.SelectedPremadeTargetMatchmakingType;
            if (targetMatchmakingType != MatchmakingType.Random2v2 && targetMatchmakingType != MatchmakingType.Clan2v2)
            {
                targetMatchmakingType = MatchmakingType.Random2v2;
            }

            bool roomRegistered = false;
            string serverRoomId = null;
            yield return StartCoroutine(ServerManager.Instance.MatchmakingCreateRoom(
                targetMatchmakingType,
                gameType,
                (success, room) =>
                {
                    roomRegistered = success && !string.IsNullOrWhiteSpace(room?.id);
                    serverRoomId = room?.id;
                },
                teamSize: 2,
                allowBots: false));

            if (!roomRegistered)
            {
                InLobbyController.ConsumePendingFriendLobbyInvitePlayer();
                Debug.LogWarning("CreateFriendLobbyRoom: server rejected room creation.");
                OverlayPanelCheck.ActivateInfoPopup(InfoLevel.Error, "Friend Lobby -huoneen luonti epäonnistui. Yritä uudelleen.");
                yield break;
            }

            if (!PhotonRealtimeClient.CreateInRoomPremadeLobbyRoom(targetMatchmakingType, gameType, roomId: serverRoomId))
            {
                InLobbyController.ConsumePendingFriendLobbyInvitePlayer();
                Debug.LogWarning($"CreateFriendLobbyRoom: Photon room creation failed to start for server room '{serverRoomId}'.");
                yield return StartCoroutine(ServerManager.Instance.MatchmakingLeaveRoom());
                OverlayPanelCheck.ActivateInfoPopup(InfoLevel.Error, "Friend Lobby -huoneen luonti epäonnistui. Yritä uudelleen.");
            }
        }

        private void OnCreateCustomRoomButtonClicked()
        {
            if (_createRoomRequestInFlight) return;
            StartCoroutine(CreateServerCustomRoomFromButton());
        }

        private IEnumerator CreateServerCustomRoomFromButton()
        {
            _createRoomRequestInFlight = true;
            try
            {
                if (!_createRoomCustom.IsCustomRoomOptionsReady) _createRoomCustom.InitializeCustomRoomOptions();
                yield return StartCoroutine(CreateServerCustomRoom());
            }
            finally
            {
                _createRoomRequestInFlight = false;
            }
        }

        private IEnumerator CreateServerCustomRoom()
        {
            if (ServerManager.Instance == null || LobbyManager.Instance == null)
            {
                OverlayPanelCheck.ActivateInfoPopup(InfoLevel.Error, "Custom room service is unavailable.");
                yield break;
            }

            // The current server API does not enforce passwords or friend/clan-only visibility.
            // Do not silently turn a private room request into a public room.
            if (_createRoomCustom.IsPrivate || _createRoomCustom.ShowToFriends || _createRoomCustom.ShowToClan)
            {
                OverlayPanelCheck.ActivateInfoPopup(InfoLevel.Warning, "Server custom rooms do not support private or scoped visibility settings yet.");
                yield break;
            }

            string customRoomId = Guid.NewGuid().ToString("N").Substring(0, 24);
            int teamSize = _createRoomCustom.PlayerCount <= 2 ? 1 : 2;
            bool created = false;
            yield return StartCoroutine(LobbyManager.Instance.StartServerCustomRoom(
                customRoomId,
                (GameType)_createRoomCustom.SelectedCustomGameModeIndex,
                teamSize,
                true,
                success => created = success));

            if (!created)
            {
                OverlayPanelCheck.ActivateInfoPopup(InfoLevel.Error, "Could not create the custom room on the server. Try again.");
            }
        }
        private void WireCreateRoomButtonFallback()
        {
            if (_createRoomFromMainMenuButton == null)
            {
                Transform buttonTransform = FindDescendantButtonTransform(InLobbyController.PopupContentsInstance != null ? InLobbyController.PopupContentsInstance.transform : transform, "CreateRoom_Button");
                if (buttonTransform != null)
                {
                    _createRoomFromMainMenuButton = buttonTransform.GetComponent<Button>() ?? buttonTransform.GetComponentInChildren<Button>(true);
                }
            }

            if (_createRoomFromMainMenuButton == null)
            {
                return;
            }

            _createRoomFromMainMenuButton.onClick.RemoveListener(OnCreateCustomRoomButtonClicked);
            _createRoomFromMainMenuButton.onClick.AddListener(OnCreateCustomRoomButtonClicked);

            TMP_Text buttonText = _createRoomFromMainMenuButton.GetComponentInChildren<TMP_Text>(true);
            if (buttonText != null)
            {
                buttonText.text = "Luo huone";
            }
        }

        private static Transform FindDescendantButtonTransform(Transform root, string targetName)
        {
            if (root == null)
            {
                return null;
            }

            foreach (Transform child in root)
            {
                if (child.name == targetName)
                {
                    return child;
                }

                Transform nested = FindDescendantButtonTransform(child, targetName);
                if (nested != null)
                {
                    return nested;
                }
            }

            return null;
        }

        private IEnumerator CreateClan2v2Room(GameType gameType)  // soulhome value for matchmaking
        {
            this.Publish(new LobbyManager.StartMatchmakingEvent(MatchmakingType.Clan2v2, gameType, teamSize: InLobbyController.SelectedTeamSize));
            yield break;
        }

        private IEnumerator CreateRandom2v2Room(GameType gameType)  // soulhome value for matchmaking
        {
            this.Publish(new LobbyManager.StartMatchmakingEvent(MatchmakingType.Random2v2, gameType, teamSize: InLobbyController.SelectedTeamSize));
            yield break;
        }

        private void JoinRoom(string roomName)
        {
            if (InLobbyController.SelectedMatchmakingType == MatchmakingType.Custom)
            {
                if (LobbyManager.IsServerCustomMatchmakingActive)
                {
                    OverlayPanelCheck.ActivateInfoPopup(InfoLevel.Warning, "Olet jo huoneessa.");
                    return;
                }

                MatchmakingRoomResponse serverRoom = _serverCustomRooms?.FirstOrDefault(room => room?.id == roomName);
                if (serverRoom == null)
                {
                    StartCoroutine(RefreshServerCustomRooms());
                    return;
                }

                StartCoroutine(LobbyManager.Instance.JoinServerMatchmakingRoom(serverRoom.id, serverRoom.roomId));
                return;
            }

            if (PhotonRealtimeClient.InRoom || !PhotonRealtimeClient.InLobby)
            {
                return;
            }

            LobbyRoomInfo room = _photonRoomList.CurrentRooms.FirstOrDefault(candidate =>
                candidate.Name == roomName && !candidate.RemovedFromList && candidate.IsOpen);
            if (room != null) PhotonRealtimeClient.JoinRoom(room.Name);
        }
        public void OnJoinedRoom()
        {
            if (_creatingRoomText.activeSelf) _creatingRoomText.SetActive(false);
            var room = PhotonRealtimeClient.LobbyCurrentRoom; // hakee pelaajan tiedot // 
            var player = PhotonRealtimeClient.LocalLobbyPlayer;
            //PhotonRealtimeClient.NickName = room.GetUniquePlayerNameForRoom(player, PhotonRealtimeClient.NickName, "");
            Debug.Log($"'{room.Name}' player name '{PhotonRealtimeClient.NickName}'");
            string shortcutInvitePlayerId = InLobbyController.ConsumePendingFriendLobbyInvitePlayer();
            if (!string.IsNullOrEmpty(shortcutInvitePlayerId))
            {
                StartCoroutine(SendShortcutInvite(shortcutInvitePlayerId));
            }
            this.Publish(new LobbyManager.StartRoomEvent());
        }

        private IEnumerator SendShortcutInvite(string playerId)
        {
            bool inviteSent = false;
            if (ServerManager.Instance != null)
            {
                yield return StartCoroutine(ServerManager.Instance.MatchmakingSendInviteToPlayer(playerId, success => inviteSent = success));
            }

            if (!inviteSent)
            {
                OverlayPanelCheck.ActivateInfoPopup(InfoLevel.Error, "Kutsun lähetys epäonnistui. Yritä uudelleen Friend Lobby -huoneessa.");
            }
        }

        private void HandleMatchmakingRoomEntered(bool isLeader)
        {
            try
            {
                if (_creatingRoomText != null && _creatingRoomText.activeSelf) _creatingRoomText.SetActive(false);
            }
            catch { }
        }

        public void OnJoinedRoomFailed(short returnCode, string message)
        {
            bool creatingTextActive = _creatingRoomText != null && _creatingRoomText.activeSelf;

            if (returnCode == LobbyErrorCode.JoinFailedPeerAlreadyJoined || (!string.IsNullOrEmpty(message) && message.IndexOf("already joined", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                if (creatingTextActive) _creatingRoomText.SetActive(false);
                Debug.LogWarning($"JoinRoomFailed ignored because the client was already joined to the room. Code={returnCode}, Message={message}");
                return;
            }

            if (creatingTextActive) _creatingRoomText.SetActive(false);
            OverlayPanelCheck.ActivateInfoPopup(InfoLevel.Warning, "Liityminen epäonnistui: huone on täysi tai ei käytettävissä.");
        }

        public void SwitchToRoom()
        {
            _roomSwitcher.SwitchRoom(InLobbyController.SelectedMatchmakingType);
        }

        private void UpdateStatus()
        {
            if (LobbyManager.IsServerCustomMatchmakingActive)
            {
                _searchPanel.ServerRoomsData = new List<MatchmakingRoomResponse>();
                return;
            }

            if (InLobbyController.SelectedMatchmakingType == MatchmakingType.Custom)
            {
                StartCoroutine(RefreshServerCustomRooms());
                return;
            }

            if (!PhotonRealtimeClient.InLobby)
            {
                _searchPanel.RoomsData = new List<LobbyRoomInfo>();
                _searchPanel.SetOnJoinRoom(JoinRoom);
                return;
            }

            List<LobbyRoomInfo> rooms = _photonRoomList.CurrentRooms.ToList();
            rooms.Sort((a, b) => string.Compare(
                $"{(a.IsOpen ? 0 : 1)}{a.Name}",
                $"{(b.IsOpen ? 0 : 1)}{b.Name}",
                StringComparison.Ordinal));
            _searchPanel.RoomsData = rooms;
            _searchPanel.SetOnJoinRoom(JoinRoom);
        }
        private IEnumerator RefreshServerCustomRoomsLoop()
        {
            while (enabled)
            {
                if (InLobbyController.SelectedMatchmakingType == MatchmakingType.Custom
                    && !LobbyManager.IsServerCustomMatchmakingActive)
                {
                    yield return StartCoroutine(RefreshServerCustomRooms());
                }
                yield return new WaitForSecondsRealtime(2f);
            }
            _serverCustomRoomRefreshHolder = null;
        }

        private IEnumerator RefreshServerCustomRooms()
        {
            if (ServerManager.Instance == null || _serverCustomRoomRefreshInFlight) yield break;
            _serverCustomRoomRefreshInFlight = true;
            try
            {
                bool success = false;
                List<MatchmakingRoomResponse> rooms = null;
                yield return StartCoroutine(ServerManager.Instance.MatchmakingGetRooms((ok, result) =>
                {
                    success = ok;
                    rooms = result;
                }));

                if (!success || rooms == null) yield break;
                _serverCustomRooms = rooms
                    .Where(room => room != null
                        && room.matchType == MatchType.CUSTOM
                        && (room.status == InviteStatus.OPEN
                            || (room.status == InviteStatus.READY && room.bots != null && room.bots.Count > 0)))
                    .OrderBy(room => room.createdAt, StringComparer.Ordinal)
                    .ToList();
                _searchPanel.ServerRoomsData = _serverCustomRooms;
                _searchPanel.SetOnJoinRoom(JoinRoom);
            }
            finally
            {
                _serverCustomRoomRefreshInFlight = false;
            }
        }

        private void HandleKickedOutOfRoom(ReasonType reason)
        {
            switch (reason)
            {
                case ReasonType.FullRoom:
                    OverlayPanelCheck.ActivateInfoPopup(InfoLevel.Error, "Virhe pelin etsimisessä, huone on täysi.");
                    //CreateCustomRoom();
                    break;
                case ReasonType.RoomLeader:
                    OverlayPanelCheck.ActivateInfoPopup(InfoLevel.Warning, "Huoneen johtaja poisti sinut huoneesta.");
                    //CreateCustomRoom();
                    break;
            }
            SignalBus.OnCloseBattlePopupRequestedSignal();
        }
    }
}
