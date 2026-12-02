using System.Collections.Generic;
using System.Linq;
using Altzone.Scripts;
using Altzone.Scripts.Config;
using Altzone.Scripts.Language;
using Altzone.Scripts.Lobby;
using Altzone.Scripts.Lobby.Wrappers;
using Altzone.Scripts.MQTT;
using Altzone.Scripts.Model.Poco.Game;
using Altzone.Scripts.Model.Poco.Player;
using Altzone.Scripts.ModelV2;
using TMPro;
using UnityEngine;

namespace MenuUi.Scripts.Lobby.InRoom
{
    /// <summary>
    /// Displays the full custom-room setup, including teams, bots and four player slots.
    /// </summary>
    public class RoomSetupManager : RoomSetupBase
    {
        [Header("Settings"), SerializeField] private TextMeshProUGUI _upperTeamText;
        [SerializeField] private TextMeshProUGUI _lowerTeamText;
        [SerializeField] private SliderToggle _toggleBotFill;
        [SerializeField] private InRoomPlayerSlot _player1Slot;
        [SerializeField] private InRoomPlayerSlot _player2Slot;
        [SerializeField] private InRoomPlayerSlot _player3Slot;
        [SerializeField] private InRoomPlayerSlot _player4Slot;

        private RectTransform _player1Rect;
        private RectTransform _player3Rect;
        private Vector2 _player1AnchorMin;
        private Vector2 _player1AnchorMax;
        private Vector2 _player3AnchorMin;
        private Vector2 _player3AnchorMax;
        private bool _oneVsOnePositionsInitialized;
        private bool _oneVsOneLayoutActive;
        private int[] _serverLocalCharacterIds;
        private bool _loadingServerLocalCharacterIds;
        private readonly Dictionary<string, ServerPlayer> _serverPlayerProfiles = new();
        private readonly HashSet<string> _loadingServerPlayerProfiles = new();

        protected override void OnEnable()
        {
            base.OnEnable();
            LobbyManager.OnServerMatchmakingRoomDataChanged += OnServerRoomDataChanged;
            if (LobbyManager.IsServerCustomMatchmakingActive) UpdateServerRoomStatus(LobbyManager.CurrentServerMatchmakingRoom);
        }

        protected override void OnDisable()
        {
            LobbyManager.OnServerMatchmakingRoomDataChanged -= OnServerRoomDataChanged;
            base.OnDisable();
        }

        private void OnServerRoomDataChanged(MQTTMatchRoomData room)
        {
            if (LobbyManager.IsServerCustomMatchmakingActive) UpdateServerRoomStatus(room);
            else UpdateStatus();
        }

        protected override void InitializeSlots()
        {
            if (_player1Slot) _player1Slot.Initialize(0);
            if (_player2Slot) _player2Slot.Initialize(1);
            if (_player3Slot) _player3Slot.Initialize(2);
            if (_player4Slot) _player4Slot.Initialize(3);
        }

        protected override void UpdateStatus()
        {
            if (LobbyManager.IsServerCustomMatchmakingActive)
                UpdateServerRoomStatus(LobbyManager.CurrentServerMatchmakingRoom);
            else
                ResetSlots();
        }
        private void UpdateServerRoomStatus(MQTTMatchRoomData room)
        {
            if (!enabled || room == null) return;

            bool oneVsOne = room.teamSize == 1;
            SetPlayerSlotLayout(oneVsOne);
            if (_player1Slot != null) _player1Slot.gameObject.SetActive(true);
            if (_player3Slot != null) _player3Slot.gameObject.SetActive(true);
            if (_player2Slot != null) _player2Slot.gameObject.SetActive(!oneVsOne);
            if (_player4Slot != null) _player4Slot.gameObject.SetActive(!oneVsOne);

            string localPlayerId = ServerManager.Instance?.Player?._id;
            EnsureServerLocalCharacterIdsLoaded();
            bool isOwner = room.ownerPlayerId == localPlayerId;
            bool canManageBots = isOwner && room.allowBots;
            Dictionary<string, int> playerPositions = room.playerPositions ?? new Dictionary<string, int>();
            List<string> readyPlayerIds = room.readyPlayerIds ?? new List<string>();
            List<MQTTMatchPlayers> players = room.players ?? new List<MQTTMatchPlayers>();
            List<MQTTBots> bots = room.bots ?? new List<MQTTBots>();
            InRoomPlayerSlot[] slots = { _player1Slot, _player2Slot, _player3Slot, _player4Slot };
            int[] emptyCharacters = { (int)CharacterID.None, (int)CharacterID.None, (int)CharacterID.None };

            for (int slotIndex = 0; slotIndex < slots.Length; slotIndex++)
            {
                InRoomPlayerSlot slot = slots[slotIndex];
                if (slot == null || (oneVsOne && slotIndex % 2 == 1)) continue;

                int serverPosition = oneVsOne ? slotIndex / 2 : slotIndex;
                KeyValuePair<string, int> playerPosition = playerPositions.FirstOrDefault(item => item.Value == serverPosition);
                string playerId = playerPosition.Key;
                if (!string.IsNullOrWhiteSpace(playerId))
                {
                    MQTTMatchPlayers player = players.FirstOrDefault(item => item?.playerId == playerId);
                    string playerName = player?.name;
                    bool isLocalPlayer = playerId == localPlayerId;
                    _serverPlayerProfiles.TryGetValue(playerId, out ServerPlayer profile);

                    if (string.IsNullOrWhiteSpace(playerName))
                        playerName = profile?.name;
                    if (string.IsNullOrWhiteSpace(playerName) && isLocalPlayer)
                        playerName = ServerManager.Instance?.Player?.name;
                    if (string.IsNullOrWhiteSpace(playerName))
                        playerName = "Player";

                    int[] characterIds = isLocalPlayer && _serverLocalCharacterIds != null
                        ? _serverLocalCharacterIds
                        : GetServerCharacterIds(profile) ?? emptyCharacters;
                    slot.SetCharacters(playerId, playerName, characterIds, isLocalPlayer, isOwner, canManageBots);
                    slot.SetServerRoomPermissions(isOwner, room.allowBots);
                    slot.SetReadyControlVisible(isLocalPlayer);
                    slot.SetReadyState(readyPlayerIds.Contains(playerId));
                    EnsureServerPlayerProfileLoaded(playerId);
                    continue;
                }

                MQTTBots bot = bots.FirstOrDefault(item => item?.position == serverPosition);
                if (bot != null)
                {
                    slot.SetBotCharacters(canManageBots);
                    slot.SetServerRoomPermissions(isOwner, room.allowBots);
                    continue;
                }

                slot.SetCharacters(null, null, null, false, false, canManageBots);
                slot.SetServerRoomPermissions(isOwner, room.allowBots);
            }

            if (_buttonStartPlay != null) _buttonStartPlay.interactable = false;
            if (_toggleBotFill != null)
            {
                _toggleBotFill.SetIsOnWithoutNotify(room.allowBots);
                _toggleBotFill.interactable = false;
            }
            if (_upperTeamText != null) _upperTeamText.text = "Team A";
            if (_lowerTeamText != null) _lowerTeamText.text = "Team B";
        }

        private void EnsureServerLocalCharacterIdsLoaded()
        {
            if (_serverLocalCharacterIds != null || _loadingServerLocalCharacterIds) return;

            string playerGuid = GameConfig.Get()?.PlayerSettings?.PlayerGuid;
            if (string.IsNullOrWhiteSpace(playerGuid)) return;

            _loadingServerLocalCharacterIds = true;
            Storefront.Get().GetPlayerData(playerGuid, playerData =>
            {
                _loadingServerLocalCharacterIds = false;
                if (playerData?.SelectedCharacterIds == null) return;

                int[] characterIds = { (int)CharacterID.None, (int)CharacterID.None, (int)CharacterID.None };
                CustomCharacterListObject[] selectedCharacters = playerData.SelectedCharacterIds;
                for (int i = 0; i < characterIds.Length && i < selectedCharacters.Length; i++)
                {
                    if (selectedCharacters[i] != null)
                        characterIds[i] = (int)selectedCharacters[i].CharacterID;
                }

                _serverLocalCharacterIds = characterIds;
                if (LobbyManager.IsServerCustomMatchmakingActive)
                    UpdateServerRoomStatus(LobbyManager.CurrentServerMatchmakingRoom);
            });
        }

        private void EnsureServerPlayerProfileLoaded(string playerId)
        {
            if (string.IsNullOrWhiteSpace(playerId)
                || _serverPlayerProfiles.ContainsKey(playerId)
                || ServerManager.Instance == null
                || !_loadingServerPlayerProfiles.Add(playerId))
                return;

            StartCoroutine(ServerManager.Instance.GetOtherPlayerFromServer(playerId, profile =>
            {
                _loadingServerPlayerProfiles.Remove(playerId);
                if (profile == null) return;

                _serverPlayerProfiles[playerId] = profile;
                if (LobbyManager.IsServerCustomMatchmakingActive)
                    UpdateServerRoomStatus(LobbyManager.CurrentServerMatchmakingRoom);
            }));
        }

        private static int[] GetServerCharacterIds(ServerPlayer profile)
        {
            int[] characterIds = { (int)CharacterID.None, (int)CharacterID.None, (int)CharacterID.None };
            int resolvedCharacterCount = 0;

            // battleCharacter_ids contains server record IDs, which usually are not
            // CharacterID values. Accept an entry only when it resolves to a local
            // character prototype.
            if (profile?.battleCharacter_ids != null)
            {
                foreach (string serverCharacterId in profile.battleCharacter_ids)
                {
                    if (resolvedCharacterCount >= characterIds.Length) break;
                    if (!int.TryParse(serverCharacterId, out int characterId)
                        || PlayerCharacterPrototypes.GetCharacter(characterId.ToString()) == null)
                        continue;

                    characterIds[resolvedCharacterCount++] = characterId;
                }
            }

            // The public player profile also includes the numeric current character.
            // Use it as the visible slot icon when battle-character records cannot be
            // mapped from this client.
            if (resolvedCharacterCount == 0
                && profile?.currentAvatarId is int currentCharacterId
                && PlayerCharacterPrototypes.GetCharacter(currentCharacterId.ToString()) != null)
            {
                characterIds[0] = currentCharacterId;
                resolvedCharacterCount++;
            }

            return resolvedCharacterCount > 0 ? characterIds : null;
        }

        private void SetPlayerSlotLayout(bool oneVsOne)
        {
            if (oneVsOne == _oneVsOneLayoutActive) return;

            if (_player1Rect == null && _player1Slot != null)
                _player1Rect = _player1Slot.transform as RectTransform;
            if (_player3Rect == null && _player3Slot != null)
                _player3Rect = _player3Slot.transform as RectTransform;

            if (_player1Rect == null || _player3Rect == null)
            {
                _oneVsOneLayoutActive = oneVsOne;
                return;
            }

            if (oneVsOne)
            {
                if (!_oneVsOnePositionsInitialized)
                {
                    _player1AnchorMin = _player1Rect.anchorMin;
                    _player1AnchorMax = _player1Rect.anchorMax;
                    _player3AnchorMin = _player3Rect.anchorMin;
                    _player3AnchorMax = _player3Rect.anchorMax;
                    _oneVsOnePositionsInitialized = true;
                }

                CenterSlotHorizontally(_player1Rect);
                CenterSlotHorizontally(_player3Rect);
            }
            else
            {
                _player1Rect.anchorMin = _player1AnchorMin;
                _player1Rect.anchorMax = _player1AnchorMax;
                _player3Rect.anchorMin = _player3AnchorMin;
                _player3Rect.anchorMax = _player3AnchorMax;
            }

            _oneVsOneLayoutActive = oneVsOne;
        }

        private static void CenterSlotHorizontally(RectTransform slot)
        {
            float width = slot.anchorMax.x - slot.anchorMin.x;
            float centeredMin = (1f - width) * 0.5f;
            slot.anchorMin = new Vector2(centeredMin, slot.anchorMin.y);
            slot.anchorMax = new Vector2(centeredMin + width, slot.anchorMax.y);
        }

        protected override void ResetSlots()
        {
            InRoomPlayerSlot[] slots = { _player1Slot, _player2Slot, _player3Slot, _player4Slot };
            foreach (InRoomPlayerSlot slot in slots)
            {
                if (slot == null) continue;
                slot.SetCharacters(null, null, null, false, false, false);
                slot.SetServerRoomPermissions(false, false);
                slot.SetReadyControlVisible(false);
                slot.SetReadyState(false);
            }
        }
    }
}
