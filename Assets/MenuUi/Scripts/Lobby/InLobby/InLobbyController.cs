using System;
using System.Collections;
using Altzone.Scripts;
using Altzone.Scripts.Battle.Photon;
using Altzone.Scripts.Config;
using Altzone.Scripts.Lobby;
using Altzone.Scripts.Lobby.Wrappers;
using Altzone.Scripts.Model.Poco.Game;
using Altzone.Scripts.Model.Poco.Player;
using Altzone.Scripts.MQTT;
using MenuUi.Scripts.Signals;
using MenuUi.Scripts.Window;
using MenuUI.Scripts;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MenuUi.Scripts.Signals
{
    public static partial class SignalBus
    {
        public delegate void BattlePopupRequestedHandler(MatchmakingType lobbygameType, MatchmakingType actualGameType, GameType gameType, int teamSize);
        public static event BattlePopupRequestedHandler OnBattlePopupRequested;
        public static void OnBattlePopupRequestedSignal(MatchmakingType lobbygameType, MatchmakingType actualGameType = MatchmakingType.None, GameType gameType = GameType.BattlePingPong, int teamSize = 2)
        {
            OnBattlePopupRequested?.Invoke(lobbygameType, actualGameType, gameType, teamSize);
        }

        public delegate void CloseBattlePopupRequestedHandler();
        public static event CloseBattlePopupRequestedHandler OnCloseBattlePopupRequested;
        public static void OnCloseBattlePopupRequestedSignal()
        {
            OnCloseBattlePopupRequested?.Invoke();
        }

        public delegate void CustomRoomSettingsRequestedHandler();
        public static event CustomRoomSettingsRequestedHandler OnCustomRoomSettingsRequested;
        public static void OnCustomRoomSettingsRequestedSignal()
        {
            OnCustomRoomSettingsRequested?.Invoke();
        }
    }
}

namespace MenuUi.Scripts.Lobby.InLobby
{
    /// <summary>
    /// Handles opening and closing the battle popup and connects player to the photon lobby.
    /// </summary>
    public class InLobbyController : AltMonoBehaviour
    {
        [SerializeField] private TopInfoPanelController _topInfoPanel;
        [SerializeField] private GameObject _popupContents;
        [SerializeField] private BattlePopupPanelManager _roomSwitcher;
        [SerializeField] private LobbyRoomListingController _roomListingController;
        // Expose the runtime instance of the popup contents so other scene components can reference it at runtime.
        public static GameObject PopupContentsInstance => Instance?._popupContents;

        // Fired when `PopupContentsInstance` is assigned or cleared at runtime.
        public static event Action<GameObject> OnPopupContentsInstanceAssigned;
        private string _currentRegion;
        private Coroutine _creatingRoomCoroutineHolder = null;

        public static InLobbyController Instance { get; private set; }
        public static MatchmakingType SelectedMatchmakingType { get; private set; }
        public static GameType SelectedGameType { get; private set; }
        public static int SelectedTeamSize { get; private set; } = 2;
        public static MatchmakingType SelectedPremadeTargetMatchmakingType { get; private set; } = MatchmakingType.Clan2v2;
        private static string _pendingFriendLobbyInvitePlayerId;

        public static void SetPremadeTargetGameType(MatchmakingType gameType)
        {
            if (gameType == MatchmakingType.Random2v2 || gameType == MatchmakingType.Clan2v2)
            {
                SelectedPremadeTargetMatchmakingType = gameType;
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            else
            {
                Instance = this;
            }

            SignalBus.OnBattlePopupRequested += OpenWindow;
            SignalBus.OnCloseBattlePopupRequested += CloseWindow;
            LobbyManager.OnMatchmakingStopped += OnMatchmakingStopped;
            LobbyManager.OnFriendLobbyJoinFailed += OnFriendLobbyJoinFailed;
            MQTTManager.OnMatchmakingInviteReceived += OnServerMatchmakingInviteReceived;
            // Register runtime popup reference for other components to find (safe to set here because serialized field is available in Awake)
            OnPopupContentsInstanceAssigned?.Invoke(PopupContentsInstance);
        }


        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            SignalBus.OnBattlePopupRequested -= OpenWindow;
            SignalBus.OnCloseBattlePopupRequested -= CloseWindow;
            LobbyManager.OnMatchmakingStopped -= OnMatchmakingStopped;
            LobbyManager.OnFriendLobbyJoinFailed -= OnFriendLobbyJoinFailed;
            MQTTManager.OnMatchmakingInviteReceived -= OnServerMatchmakingInviteReceived;
            if (PopupContentsInstance == _popupContents)
            {
                OnPopupContentsInstanceAssigned?.Invoke(null);
            }
        }


        public void OnEnable()
        {
            //base.OnEnable();

            //var cloudRegion = PhotonNetwork.NetworkingClient?.CloudRegion;
            var gameConfig = GameConfig.Get();
            var playerSettings = gameConfig.PlayerSettings;
            var photonRegion = string.IsNullOrEmpty(playerSettings.PhotonRegion) ? null : playerSettings.PhotonRegion;
            //Debug.Log($"OnEnable {PhotonNetwork.NetworkClientState} CloudRegion={cloudRegion} PhotonRegion={photonRegion}");
            /*if (PhotonWrapper.IsConnectedToMasterServer && photonRegion != cloudRegion)
            {
                // We need to disconnect from current region because it is not the same as in player settings.
                PhotonLobby.Disconnect();
            }*/
            _topInfoPanel.Reset();
            UpdateTitle();
            _topInfoPanel.LobbyTextLiteral = string.Empty;
            //StartCoroutine(StartLobby(playerSettings.PlayerGuid, playerSettings.PhotonRegion));
        }

        public void OnDisable()
        {
            CloseWindow();
        }

        private void UpdateTitle()
        {
            // Save region for later use because getting it is not cheap (b ut not very expensive either). 
            _currentRegion = PhotonRealtimeClient.CloudRegion != null ? PhotonRealtimeClient.CloudRegion : "";
            _topInfoPanel.TitleText = $"{Application.productName} {PhotonRealtimeClient.GameVersion}";
        }

        private void Update()
        {
            if (!PhotonRealtimeClient.InLobby && !PhotonRealtimeClient.InRoom)
            {
                _topInfoPanel.LobbyTextLiteral = "Wait";
                return;
            }
            UpdateTitle();
            var playerCount = PhotonRealtimeClient.CountOfPlayers;
            _topInfoPanel.LobbyText = new string[2] { _currentRegion, PhotonRealtimeClient.GetPing().ToString()};
            _topInfoPanel.PlayerCountText = playerCount.ToString();
            _topInfoPanel.MatchmakingCountText = LobbyManager.ServerMatchmakingPlayerCount.ToString();
        }

        /*public void OnDisconnected(DisconnectCause cause)
        {
            Debug.Log($"OnDisconnected {cause}");

            if (cause != DisconnectCause.DisconnectByClientLogic && cause != DisconnectCause.DisconnectByServerLogic)
            {
                OnEnable();
            }
        }*/


        private void OpenWindow(MatchmakingType matchmakingType, MatchmakingType actualMatchmakingType = MatchmakingType.None, GameType gameType = GameType.BattlePingPong, int teamSize = 2)
        {
            SelectedTeamSize = Mathf.Clamp(teamSize, 1, 2);
            _popupContents.SetActive(true);
            // Ensure top info shows current values when popup opens
            RefreshTopInfo();

            // Checking if we are in room or matchmaking room depending on the game mode which would prevent changing the selected game type
            switch (matchmakingType)
            {
                case MatchmakingType.Custom:
                    if (LobbyManager.IsServerMatchmakingActive)
                    {
                        _roomSwitcher.SwitchRoom(matchmakingType);
                        return;
                    }
                    if (PhotonRealtimeClient.InRoom)
                    {
                        if (matchmakingType == SelectedMatchmakingType)
                        {
                            _roomSwitcher.SwitchRoom(matchmakingType);
                            return;
                        }
                        else
                        {
                            // Stop matchmaking coroutines before leaving to switch game type
                            LobbyManager.Instance.StopMatchmakingCoroutines();
                            PhotonRealtimeClient.LeaveRoom();
                        }
                    }

                    SelectedMatchmakingType = matchmakingType;
                    SelectedGameType = gameType;
                    _roomSwitcher.OpenConfirmWindow(matchmakingType);
                    return;
                case MatchmakingType.Clan2v2:
                case MatchmakingType.Random2v2:
                    bool currentRoomGameTypeMatches = false;
                    try
                    {
                        var currRoom = PhotonRealtimeClient.LobbyCurrentRoom;
                        if (currRoom != null)
                        {
                            var gt = currRoom.GetCustomProperty<int>(PhotonBattleRoom.MatchmakingKey);
                            currentRoomGameTypeMatches = gt == (int)matchmakingType
                                && currRoom.GetCustomProperty<int>(PhotonBattleRoom.TeamSizeKey, 2) == SelectedTeamSize;
                        }
                    }
                    catch { }

                    if (LobbyManager.IsServerMatchmakingActive)
                    {
                        _roomSwitcher.SwitchToMatchmakingPanel(LobbyManager.IsLocalServerMatchmakingOwner);
                        return;
                    }
                    if (PhotonRealtimeClient.InRoom) // If we are in a custom or premade room
                    {
                        // Checking if the game type changed, if it didn't we don't want to do anything but if it did we leave the room
                        if (currentRoomGameTypeMatches)
                        {
                            return;
                        }
                        else
                        {
                            // Stop matchmaking coroutines before leaving to switch game type
                            LobbyManager.Instance.StopMatchmakingCoroutines();
                            PhotonRealtimeClient.LeaveRoom();
                        }
                    }
                    break;
                case MatchmakingType.FriendLobby:
                    bool currentFriendRoomMatches = false;
                    try
                    {
                        var currRoom = PhotonRealtimeClient.LobbyCurrentRoom;
                        if (currRoom != null)
                        {
                            var gt = currRoom.GetCustomProperty<int>(PhotonBattleRoom.MatchmakingKey);
                            currentFriendRoomMatches = gt == (int)matchmakingType;
                            SelectedPremadeTargetMatchmakingType = actualMatchmakingType;
                        }
                    }
                    catch { }

                    if (LobbyManager.IsServerMatchmakingActive)
                    {
                        _roomSwitcher.SwitchToMatchmakingPanel(LobbyManager.IsLocalServerMatchmakingOwner);
                        return;
                    }
                    if (PhotonRealtimeClient.InRoom)
                    {
                        if (currentFriendRoomMatches)
                        {
                            _roomSwitcher.SwitchRoom(MatchmakingType.FriendLobby);
                            return;
                        }

                        LobbyManager.Instance.StopMatchmakingCoroutines();
                        PhotonRealtimeClient.LeaveRoom();
                    }
                    break;
                default:
                    return;
            }

            SelectedMatchmakingType = matchmakingType;
            SelectedGameType = gameType;
            SelectedPremadeTargetMatchmakingType = actualMatchmakingType;

            // Starting creating room of a selected game type if the coroutine is not already running
            if (_creatingRoomCoroutineHolder != null) return;
            _roomSwitcher.ClosePanels();
            _creatingRoomCoroutineHolder = StartCoroutine(_roomListingController.StartCreatingRoom(SelectedMatchmakingType, SelectedGameType, () =>
            {
                _creatingRoomCoroutineHolder = null;
            }));
        }


        public void CloseWindow()
        {
            _roomSwitcher.ClosePanels();
            _popupContents.SetActive(false);
        }

        private void OnMatchmakingStopped()
        {
            // Any matchmaking stop should close the battle popup to avoid stale queue UI.
            CloseWindow();
        }

        private void RefreshTopInfo()
        {
            try
            {
                UpdateTitle();
                if (_topInfoPanel != null)
                {
                    _topInfoPanel.LobbyText = new string[2] { _currentRegion, PhotonRealtimeClient.GetPing().ToString() };
                    _topInfoPanel.PlayerCountText = PhotonRealtimeClient.CountOfPlayers.ToString();
                    _topInfoPanel.MatchmakingCountText = LobbyManager.ServerMatchmakingPlayerCount.ToString();
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"RefreshTopInfo failed: {ex.Message}");
            }
        }

        private void CharacterButtonOnClick()
        {
            Debug.Log($"{PhotonRealtimeClient.LobbyNetworkClientState}");
        }

        private void RoomButtonOnClick()
        {
            Debug.Log($"{PhotonRealtimeClient.LobbyNetworkClientState}");
        }

        private void RaidButtonOnClick()
        {
            SceneManager.LoadScene("te-test-raid-demo");
        }

        private void QuickGameButtonOnClick()
        {
            Debug.Log($"{PhotonRealtimeClient.LobbyNetworkClientState}");
        }

        private void ShowServerMatchmakingInvite(
            string roomId,
            string customRoomId,
            string inviterUserName,
            MatchmakingType roomType,
            MatchmakingType targetGameType,
            int gameType)
        {
            if (string.IsNullOrEmpty(roomId)) return;

            string inviterName = ResolveOnlinePlayerName(inviterUserName);
            string message;
            if (roomType == MatchmakingType.Custom)
            {
                string customGameType = ((GameType)gameType).GetString();
                message = $"{inviterName} kutsui sinut mukautettuun huoneeseen ({customGameType}).\n\nLiitytaanko huoneeseen?";
            }
            else
            {
                string targetMode = targetGameType == MatchmakingType.Clan2v2 ? "Clan 2v2" : "Random 2v2";
                message = $"{inviterName} kutsui sinut Friend Lobby -huoneeseen.\n\nHaettava pelimuoto: {targetMode}.\n\nLiitytaanko huoneeseen?";
            }

            bool popupShown = InviteDecisionPopupHandler.RequestInviteDecisionPrompt(
                message,
                "Liity",
                "Hylkää",
                accepted =>
                {
                    if (accepted)
                    {
                        OpenBattlePopupForInviteAccept(roomType);
                        if (roomType == MatchmakingType.Custom)
                            LobbyManager.Instance?.StartCoroutine(LobbyManager.Instance.JoinServerMatchmakingRoom(
                                roomId,
                                customRoomId,
                                resolveCustomRoomId: true));
                        else
                            LobbyManager.Instance?.JoinFriendLobbyRoom(roomId);
                    }
                });

            if (!popupShown)
            {
                Debug.LogWarning("ShowServerMatchmakingInvite: decision popup unavailable; invite was ignored.");
                OverlayPanelCheck.ActivateInfoPopup(InfoLevel.Warning, "Friend Lobby -kutsu saatu, mutta vahvistusikkunaa ei voitu avata. Kutsu hylättiin turvallisuussyista.");
            }
        }

        public static void SetPendingFriendLobbyInvitePlayer(string playerId)
        {
            _pendingFriendLobbyInvitePlayerId = playerId;
        }

        public static string ConsumePendingFriendLobbyInvitePlayer()
        {
            string playerId = _pendingFriendLobbyInvitePlayerId;
            _pendingFriendLobbyInvitePlayerId = null;
            return playerId;
        }

        private void OnServerMatchmakingInviteReceived(MQTTMatchInvite invite)
        {
            if (invite == null) return;

            string roomId = invite.id;
            if (string.IsNullOrWhiteSpace(roomId))
            {
                Debug.LogWarning("OnServerMatchmakingInviteReceived: invite did not contain a room id.");
                return;
            }

            bool customRoomInvite = invite.matchType == MatchType.CUSTOM;
            MatchmakingType roomType = customRoomInvite ? MatchmakingType.Custom : MatchmakingType.FriendLobby;
            MatchmakingType targetGameType = invite.matchType switch
            {
                MatchType.CLAN => MatchmakingType.Clan2v2,
                MatchType.RANDOM => MatchmakingType.Random2v2,
                _ => MatchmakingType.Random2v2
            };

            MQTTMatchPlayers inviter = invite.senderPlayer ?? invite.ownerPlayer;
            string inviterName = inviter?.name ?? inviter?.playerId ?? string.Empty;
            if (!customRoomInvite) SetPremadeTargetGameType(targetGameType);
            ShowServerMatchmakingInvite(roomId, invite.roomId, inviterName, roomType, targetGameType, invite.gameType);
        }

        private void OpenBattlePopupForInviteAccept(MatchmakingType roomType)
        {
            SelectedMatchmakingType = roomType == MatchmakingType.Custom ? MatchmakingType.Custom : MatchmakingType.FriendLobby;

            if (_popupContents != null && !_popupContents.activeSelf)
            {
                _popupContents.SetActive(true);
            }

            RefreshTopInfo();
            _roomSwitcher?.SwitchRoom(SelectedMatchmakingType);
        }

        private string ResolveOnlinePlayerName(string userId)
        {
            if (string.IsNullOrEmpty(userId)) return "Pelaaja";

            try
            {
                var onlinePlayers = ServerManager.Instance?.OnlinePlayers;
                if (onlinePlayers != null)
                {
                    foreach (ServerOnlinePlayer player in onlinePlayers)
                    {
                        if (player == null || player._id != userId) continue;
                        if (!string.IsNullOrWhiteSpace(player.name)) return player.name;
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"ResolveOnlinePlayerName failed: {ex.Message}");
            }

            return userId;
        }

        private void OnFriendLobbyJoinFailed(string roomName, short returnCode, string message)
        {
            bool isRoomFull = returnCode == 32765
                || (!string.IsNullOrEmpty(message) && message.ToLowerInvariant().Contains("game full"));

            string popupMessage = isRoomFull
                ? "Friend Lobby -kutsuun liittyminen epaonnistui: huone on taynna tai kutsu ei ole enaa voimassa."
                : "Friend Lobby -kutsuun liittyminen epaonnistui. Yrita uudelleen, jos kutsu on yha voimassa.";

            OverlayPanelCheck.ActivateInfoPopup(InfoLevel.Warning, popupMessage);
            // Close the battle popup since join failed and we're not in the FriendLobby room
            try { CloseWindow(); } catch (Exception ex) { Debug.LogWarning($"OnFriendLobbyJoinFailed: failed to close popup: {ex.Message}"); }
        }
    }
}
