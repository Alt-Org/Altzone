using System;
using System.Collections.Generic;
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
    /// Handles spawning the room list buttons to the search panel in Battle Popup.
    /// </summary>
    public class RoomSearchPanelController : MonoBehaviour
    {
        [SerializeField] private GameObject _slotPrefab;
        [SerializeField] private Transform _content;
        [SerializeField] private TextMeshProUGUI _noRoomText;
        private List<LobbyRoomInfo> _roomsData;
        private List<MatchmakingRoomResponse> _serverRoomsData;
        private Action<string> _onJoinRoom;

        public List<LobbyRoomInfo> RoomsData {
            set
            {
                _roomsData = value;
                _serverRoomsData = null;
                if (_roomsData != null)
                {
                    if(gameObject.activeSelf)
                    UpdatePanelContent();
                }
            }
        }

        public List<MatchmakingRoomResponse> ServerRoomsData
        {
            set
            {
                _serverRoomsData = value;
                _roomsData = null;
                if (_serverRoomsData != null && gameObject.activeSelf) UpdatePanelContent();
            }
        }

        private void OnEnable()
        {
            if (_roomsData != null || _serverRoomsData != null) UpdatePanelContent();
        }

        public void SetOnJoinRoom(Action<string> onJoinRoom)
        {
            if(_onJoinRoom == null) _onJoinRoom = onJoinRoom;
        }

        private void UpdatePanelContent()
        {
            if (_slotPrefab == null) return;
            if (_content == null) return;

            ResetPanel(_content);

            if (!_noRoomText.gameObject.activeSelf) _noRoomText.gameObject.SetActive(true);
            if (_serverRoomsData != null)
            {
                bool alternateServerColour = false;
                foreach (MatchmakingRoomResponse room in _serverRoomsData)
                {
                    if (room == null || room.matchType != MatchType.CUSTOM) continue;
                    GameObject buttonObject = Instantiate(_slotPrefab, _content);
                    RoomSlot roomSlot = buttonObject.GetComponent<RoomSlot>();
                    if (roomSlot == null) continue;

                    roomSlot.SetServerInfo(room, alternateServerColour);
                    Button button = buttonObject.GetComponentInChildren<Button>();
                    bool hasReplaceableBot = room.bots != null && room.bots.Count > 0;
                    bool canJoin = room.status == InviteStatus.OPEN || (room.status == InviteStatus.READY && hasReplaceableBot);
                    if (button != null)
                    {
                        button.interactable = canJoin;
                        button.onClick.RemoveAllListeners();
                        if (canJoin) button.onClick.AddListener(() => _onJoinRoom?.Invoke(room.id));
                    }
                    alternateServerColour = !alternateServerColour;
                }

                _noRoomText.gameObject.SetActive(_content.childCount == 0);
                return;
            }

            bool i = false;
            foreach(LobbyRoomInfo roomInfo in _roomsData)
            {
                bool gameTypePropertyExist = roomInfo.CustomProperties.TryGetValue(PhotonBattleLobbyRoom.GameTypeKey, out int gameType);
                if (gameTypePropertyExist && gameType == (int)MatchmakingType.Custom)
                {
                    GameObject button = Instantiate(_slotPrefab, _content);
                    RoomSlot roomSlot = button.GetComponent<RoomSlot>();
                    if (roomSlot != null)
                    {
                        UpdateButton(roomSlot, roomInfo, i, _onJoinRoom);
                    }
                    if (_noRoomText.gameObject.activeSelf) _noRoomText.gameObject.SetActive(false);
                }
                i = !i;
            }
        }

        private void UpdateButton(RoomSlot slot, LobbyRoomInfo room, bool alternativeStyle, Action<string> onJoinRoom)
        {
            Button button = slot.transform.GetComponentInChildren<Button>();

            button.onClick.RemoveAllListeners();
            button.interactable = room.IsOpen;
            if (room.IsOpen)
            {
                button.onClick.AddListener(() => onJoinRoom(room.Name));
            }

            slot.SetInfo(room, alternativeStyle);
        }

        private static void ResetPanel(Transform parent)
        {
            var childCount = parent.childCount;
            for (var i = childCount - 1; i >= 0; --i)
            {
                var child = parent.GetChild(i).gameObject;
                Destroy(child);
            }
        }

    }
}
