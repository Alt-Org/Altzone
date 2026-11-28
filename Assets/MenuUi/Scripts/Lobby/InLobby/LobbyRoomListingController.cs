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
using Altzone.Scripts.Model.Poco.Player;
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
    /// Handles calling the photon methods for creating a new room or joining a room, and forwarding the photon room list to RoomSearchPanelController.
    /// </summary>
    public class LobbyRoomListingController : AltMonoBehaviour
    {
        private const string DefaultRoomNameCustom = "Custom ";

        [SerializeField] private RoomSearchPanelController _searchPanel;
        [SerializeField] private BattlePopupPanelManager _roomSwitcher;
        [SerializeField] private CreateRoomCustom _createRoomCustom;
        [SerializeField] private Button _createRoomFromMainMenuButton;
        [SerializeField] private PasswordPopup _passwordPopup;
        [SerializeField] private GameObject _creatingRoomText;

        private PhotonRoomList _photonRoomList;
        private JoinIntent _pendingJoinIntent = JoinIntent.None;
        private bool _createRoomRequestInFlight;
        private List<MatchmakingRoomResponse> _serverCustomRooms = new();
        private Coroutine _serverCustomRoomRefreshHolder;

        private enum JoinIntent
        {
            None,
            CustomCreate,
            ManualRoomJoin
        }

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
            if (LobbyManager.IsServerMatchmakingActive && _creatingRoomText != null && _creatingRoomText.activeSelf)
            {
                _creatingRoomText.SetActive(false);
            }
            _photonRoomList.OnRoomsUpdated += UpdateStatus;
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
            _pendingJoinIntent = JoinIntent.None;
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
                        case MatchmakingType.Custom:
                            if (!_createRoomCustom.IsCustomRoomOptionsReady) _createRoomCustom.InitializeCustomRoomOptions();
                            yield return StartCoroutine(CreateServerCustomRoom());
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
                yield return new WaitUntil(() => PhotonRealtimeClient.InLobby);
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
                _pendingJoinIntent = JoinIntent.None;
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
            Debug.Log($"{roomName}");
            if (InLobbyController.SelectedMatchmakingType == MatchmakingType.Custom
                && !LobbyManager.IsServerCustomMatchmakingActive)
            {
                MatchmakingRoomResponse serverRoom = _serverCustomRooms?.FirstOrDefault(room => room?.id == roomName);
                if (serverRoom == null)
                {
                    StartCoroutine(RefreshServerCustomRooms());
                    return;
                }

                StartCoroutine(LobbyManager.Instance.JoinServerMatchmakingRoom(serverRoom.id, serverRoom.roomId));
                return;
            }

            if (PhotonRealtimeClient.InRoom)
            {
                var currentRoom = PhotonRealtimeClient.LobbyCurrentRoom;
                if (currentRoom != null && string.Equals(currentRoom.Name, roomName, StringComparison.Ordinal))
                {
                    OverlayPanelCheck.ActivateInfoPopup(InfoLevel.Warning, "Olet jo tässä huoneessa.");
                }
                else
                {
                    Debug.LogWarning($"JoinRoom skipped for '{roomName}': client is already in room '{currentRoom?.Name ?? "<unknown>"}'.");
                }

                return;
            }

            if (!PhotonRealtimeClient.InLobby)
            {
                Debug.LogWarning($"JoinRoom skipped for '{roomName}': client is not in lobby.");
                return;
            }

            var rooms = _photonRoomList.CurrentRooms.ToList();
            foreach (var roomInfo in rooms)
            {
                if (roomInfo.Name.Equals(roomName, StringComparison.Ordinal) && !roomInfo.RemovedFromList && roomInfo.IsOpen)
                {
                    // Asking for password if there is one
                    if (roomInfo.CustomProperties.TryGetValue(PhotonBattleRoom.PasswordKey, out object passwordHashObj) && passwordHashObj is string passwordHash && !string.IsNullOrEmpty(passwordHash))
                    {
                        StartCoroutine(_passwordPopup.AskForPassword(passwordInput =>
                        {
                            if (RoomPasswordMatches(passwordHash, passwordInput))
                            {
                                _pendingJoinIntent = JoinIntent.ManualRoomJoin;
                                PhotonRealtimeClient.JoinRoom(roomInfo.Name);
                            }
                            else
                            {
                                OverlayPanelCheck.ActivateInfoPopup(InfoLevel.Error, "Salasana on väärin.");
                            }
                            _passwordPopup.ClosePopup();
                        }));
                        return;
                    }

                    _pendingJoinIntent = JoinIntent.ManualRoomJoin;
                    PhotonRealtimeClient.JoinRoom(roomInfo.Name);
                    break;
                }
            }
        }

        public void OnJoinedRoom()
        {
            _pendingJoinIntent = JoinIntent.None;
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
                _pendingJoinIntent = JoinIntent.None;
                Debug.LogWarning($"JoinRoomFailed ignored because the client was already joined to the room. Code={returnCode}, Message={message}");
                return;
            }

            if (creatingTextActive) _creatingRoomText.SetActive(false);
            _pendingJoinIntent = JoinIntent.None;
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

            if (InLobbyController.SelectedMatchmakingType == MatchmakingType.Custom && PhotonRealtimeClient.InLobby)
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

            var rooms = _photonRoomList.CurrentRooms.ToList();
            rooms.Sort((a, b) =>
            {
                // First open rooms by name, then closed (aka playing) rooms by name
                var strA = $"{(a.IsOpen ? 0 : 1)}{a.Name}";
                var strB = $"{(b.IsOpen ? 0 : 1)}{b.Name}";
                return string.Compare(strA, strB, StringComparison.Ordinal);
            });

            rooms = FilterCustomRooms(rooms);

            _searchPanel.RoomsData = rooms;
            _searchPanel.SetOnJoinRoom(JoinRoom);
        }

        private IEnumerator RefreshServerCustomRoomsLoop()
        {
            while (enabled)
            {
                if (InLobbyController.SelectedMatchmakingType == MatchmakingType.Custom
                    && PhotonRealtimeClient.InLobby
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
            if (ServerManager.Instance == null) yield break;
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

        private List<LobbyRoomInfo> FilterCustomRooms(List<LobbyRoomInfo> rooms)
        {
            if (rooms == null)
            {
                return rooms;
            }

            // Get local player data (from local DataStore) for friend list and clan id checks
            PlayerData localPlayerData = null;
            try
            {
                string uniqueId = ServerManager.Instance?.Player?.uniqueIdentifier;
                if (!string.IsNullOrEmpty(uniqueId))
                {
                    Storefront.Get().GetPlayerData(uniqueId, pd => localPlayerData = pd);
                }
            }
            catch { localPlayerData = null; }

            return rooms.Where(room =>
            {
                if (room == null || room.CustomProperties == null)
                {
                    return false;
                }

                if (!room.CustomProperties.TryGetValue(PhotonBattleRoom.MatchmakingKey, out object gameTypeValue) || gameTypeValue is not int gameType || gameType != (int)MatchmakingType.Custom)
                {
                    return false;
                }

                // If room is marked show-to-friends only (sf), only show if the local player is friends with the room leader
                if (room.CustomProperties.TryGetValue(PhotonBattleRoom.ShowToFriendsKey, out object sfObj) && sfObj is bool sf && sf)
                {
                    string leaderId = null;
                    if (room.CustomProperties.TryGetValue(PhotonBattleRoom.LeaderIdKey, out object lidObj) && lidObj is string lid)
                    {
                        leaderId = lid;
                    }

                    bool allowed = false;
                    // Allow if the local player is the leader
                    if (!string.IsNullOrEmpty(leaderId))
                    {
                        if (localPlayerData != null && localPlayerData.Id == leaderId) allowed = true;
                        // Check friend list
                        if (!allowed && localPlayerData?.friendPlayers != null)
                        {
                            foreach (var fp in localPlayerData.friendPlayers)
                            {
                                if (fp != null && fp._id == leaderId)
                                {
                                    allowed = true; break;
                                }
                            }
                        }
                    }

                    if (!allowed) return false;
                }

                // If room is marked show-to-clan only (sc), only show if local player's clan matches
                if (room.CustomProperties.TryGetValue(PhotonBattleRoom.ShowToClanKey, out object scObj) && scObj is bool sc && sc)
                {
                    string roomClanId = null;
                    if (room.CustomProperties.TryGetValue(PhotonBattleRoom.ClanNameKey, out object rclan) && rclan is string rcid)
                    {
                        roomClanId = rcid;
                    }

                    string myClanId = ServerManager.Instance?.Player?.clan_id ?? localPlayerData?.ClanId;
                    if (string.IsNullOrEmpty(roomClanId) || string.IsNullOrEmpty(myClanId) || !roomClanId.Equals(myClanId, StringComparison.Ordinal))
                    {
                        return false;
                    }
                }

                return true;
            }).ToList();
        }

        private static bool RoomPasswordMatches(string storedPasswordValue, string passwordInput)
        {
            if (string.IsNullOrEmpty(storedPasswordValue))
            {
                return false;
            }

            string normalizedInput = passwordInput?.Trim() ?? string.Empty;
            bool looksLikeHash = storedPasswordValue.Length == 64 && storedPasswordValue.All(character =>
                (character >= '0' && character <= '9') ||
                (character >= 'a' && character <= 'f'));

            if (looksLikeHash)
            {
                string enteredPasswordHash = PhotonRealtimeClient.HashRoomPassword(normalizedInput);
                return string.Equals(storedPasswordValue, enteredPasswordHash, StringComparison.Ordinal);
            }

            return string.Equals(storedPasswordValue.Trim(), normalizedInput, StringComparison.Ordinal);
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
