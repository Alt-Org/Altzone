using Altzone.Scripts.Battle.Photon;
using Altzone.Scripts.Lobby;
using Altzone.Scripts.Lobby.Wrappers;
using Altzone.Scripts.MQTT;
using Photon.Client.StructWrapping;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MenuUi.Scripts.Lobby.InLobby
{
    /// <summary>
    /// Sets the visual elements for RoomSlot button which is instansiated to SearchPanel in Battle popup.
    /// </summary>
    public class RoomSlot : MonoBehaviour
    {
        [Header("GameObject references")]
        [SerializeField] private TMP_Text _roomName;
        [SerializeField] private TMP_Text _roomGameType;
        [SerializeField] private TMP_Text _roomPlayerCount;
        [SerializeField] private Image _openStatusLockImage;
        [SerializeField] private Image _backgroundImage;
        [SerializeField] private Button _joinButton;
        [Header("GameObject references")]
        [SerializeField] private Color _mainColour;
        [SerializeField] private Color _alternativeColour;
        [Header("Sprite references")]
        [SerializeField] private Sprite _lockedSprite;
        [SerializeField] private Sprite _unlockedSprite;

        public Button JoinButton { get => _joinButton; }


        /// <summary>
        /// Set visual elements for this room slot button.
        /// </summary>
        /// <param name="roomInfo">The room's info for this room slot button.</param>
        public void SetInfo(LobbyRoomInfo roomInfo, bool altColour)
        {
            if (altColour) _backgroundImage.color = _alternativeColour;
            else _backgroundImage.color = _mainColour;

            if (roomInfo.CustomProperties.ContainsKey(PhotonBattleRoom.VisibleRoomNameKey))
            {
                string name = (string)roomInfo.CustomProperties[PhotonBattleRoom.VisibleRoomNameKey];
                _roomName.text = name;
            }
            else
                _roomName.text = roomInfo.Name;
            if (altColour) _roomName.color = Color.black;
            else _roomName.color = Color.white;
                _roomPlayerCount.text = $"{roomInfo.PlayerCount}/4";
            if (altColour) _roomPlayerCount.color = Color.black;
            else _roomPlayerCount.color = Color.white;

            if (roomInfo.CustomProperties.TryGetValue(PhotonBattleRoom.GameTypeKey, out int gameType))
            {
                _roomGameType.text = ((GameType)gameType).GetString();
                if (altColour) _roomGameType.color = Color.black;
                else _roomGameType.color = Color.white;
            }

            bool hasPassword = roomInfo.CustomProperties.ContainsKey(PhotonBattleRoom.PasswordKey);

            if (hasPassword)
            {
                _openStatusLockImage.sprite = _lockedSprite;
            }
            else
            {
                _openStatusLockImage.sprite = _unlockedSprite;
            }
        }

        public void SetServerInfo(MatchmakingRoomResponse room, bool altColour)
        {
            if (altColour) _backgroundImage.color = _alternativeColour;
            else _backgroundImage.color = _mainColour;

            string id = room?.id ?? string.Empty;
            _roomName.text = id.Length > 8 ? $"Custom {id.Substring(0, 8)}" : $"Custom {id}";
            _roomName.color = altColour ? Color.black : Color.white;
            int maxPlayers = Mathf.Max(2, room.teamSize * 2);
            int occupied = (room.players?.Count ?? 0) + (room.bots?.Count ?? 0);
            _roomPlayerCount.text = $"{occupied}/{maxPlayers}";
            _roomPlayerCount.color = altColour ? Color.black : Color.white;
            _roomGameType.text = ((GameType)room.gameType).GetString();
            _roomGameType.color = altColour ? Color.black : Color.white;
            _openStatusLockImage.sprite = _unlockedSprite;
        }
    }
}
