using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using Altzone.Scripts.Model.Poco.Clan;
using UnityEngine.UI;
using MenuUI.Scripts.SoulHome;
using Newtonsoft.Json.Linq;
using System.Linq;
using System;
//using static ServerManager;
using Random = UnityEngine.Random;
using Altzone.Scripts.Config;
using Altzone.Scripts;
using Altzone.Scripts.Model.Poco.Player;
using Altzone.Scripts.Model.Poco.Game;
using System.Collections.ObjectModel;
using UnityEngine.U2D.Animation;

namespace MenuUI.Scripts.SoulHome {

    public class SoulHomeLoad : MonoBehaviour
    {
        private SoulHome _soulHomeRooms;
        [Tooltip("Instead of getting information from the server, generate random information."), SerializeField] private bool _ignoreServer;
        [Tooltip("Amount of rooms for local generation."), SerializeField] private int _roomAmount = 30;
        [Tooltip("Instead of getting furniture from the server, generate random furniture."), SerializeField] private bool _ignoreFurniture;
        [Tooltip("Is the representation isometric or not?"), SerializeField] private bool _isometric;
        [Tooltip("Use random colours when using random info"), SerializeField] private bool _randomColour;
        [Tooltip("Rooms created at the start. The rest are created in the background"), SerializeField] private int _initialRoomCount = 3;
        [Tooltip("Milliseconds per frame the loading may use"), SerializeField] private float _frameBudgetMs = 5f;

        [SerializeField] private GameObject _roomPositions;
        [SerializeField] private GameObject _roomPrefab;
        [SerializeField] private FurnitureTrayHandler _trayHandler;
        [SerializeField] private SoulHomeController _soulHomeController;
        [SerializeField] private TowerController _towerController;
        [SerializeField] private GameObject _avatarPlaceholder;
        [SerializeField] private Camera _towerCamera;
        [SerializeField] private ClanPlayerFetcher _clanPlayerFetcher;
        [SerializeField] private SpriteLibraryAsset _avatarSpriteLibrary; // not used?

        private List<Furniture> _furnitureList = null;

        private const string SERVER_ADDRESS = "https://altzone.fi/api/soulhome";

        private bool _furnitureFetchFinished = false;
        private bool _roomsReady = false;
        private bool _furnituresSet = false;
        private bool _loadFinished = false;
        private bool _loginStatusChanged = false;
        private bool _refreshInProgress = false;

        private int _runningCoroutines = 0;


        private const int AvatarsPerRoom = 3;
        // Indexed by room position. Null until the room is created.
        private RoomData[] _loadedRooms;
        private int _loadedRoomCount = 0;
        private Bounds _firstRoomBounds;
        // Rooms whose characters are still waiting to be spawned, once per character. See UpdateRoomLoading.
        private readonly Queue<int> _pendingAvatarRooms = new();

        private readonly System.Diagnostics.Stopwatch _frameStopwatch = new();
        private int _frameBudgetFrame = -1;
        // Changes when the soulhome is cleared, so a room still being created for the old soulhome is thrown away.
        private int _loadGeneration = 0;
        private BackgroundRoom _backgroundRoom;

        public bool LoadFinished { get => _loadFinished;}
        /// <summary>The rooms by room position, null for the ones that aren't created yet. Empty while the soulhome reloads.</summary>
        public IReadOnlyList<RoomData> LoadedRooms => _loadedRooms != null ? _loadedRooms : Array.Empty<RoomData>();

        // Start is called before the first frame update
        void Start()
        {
            RefreshSoulHome();
            ServerManager.OnLogInStatusChanged += UpdateOnLoginStatusChanged;
        }

        private void OnDestroy()
        {
            ServerManager.OnLogInStatusChanged -= UpdateOnLoginStatusChanged;
        }

        private void OnEnable()
        {
            if (_loginStatusChanged)
            {
                _loginStatusChanged = false;
                RefreshSoulHome();
            }
            else if (_refreshInProgress)
            {
                StopCoroutine(RefreshCoroutine());
                _refreshInProgress = false;
                StopCoroutine(HomeLoad());
                StopCoroutine(LoadRooms());
                StopCoroutine(LoadFurniture());
                StopCoroutine(SpawnAvatar());
                _runningCoroutines = 0;
                RefreshSoulHome();
            }
            // Coroutines stop when the window is closed, so the room loading continues from here.
            else if (_loadFinished && !AllRoomsLoaded)
            {
                StartCoroutine(RoomLoading());
            }
        }

        private void UpdateOnLoginStatusChanged(bool isLoggedIn)
        {
            _loginStatusChanged = isLoggedIn;
        }

        private void RefreshSoulHome()
        {
            if (!_refreshInProgress)
            {
                StartCoroutine(RefreshCoroutine());
            }
        }

        private IEnumerator RefreshCoroutine()
        {
            _refreshInProgress = true;

            ClearSoulHome();

            _clanPlayerFetcher.RefreshClanMembersPlayerData();

            _roomAmount = ServerManager.Instance.Clan != null ? ServerManager.Instance.Clan.playerCount : 1;
            if (_roomAmount > 30)
            {
                Debug.LogError($"Clan has more players ({_roomAmount}) than allowed, setting room count to 30.");
                _roomAmount = 30;
            }

            RunTracked(HomeLoad());
            //TestCode();
            RunTracked(LoadRooms());
            RunTracked(LoadFurniture());
            RunTracked(SpawnAvatar());

            // wait until the above Coroutines have finished
            // to make sure this doesn't run again until it is finished
            yield return WaitForLoadFinish();

            _refreshInProgress = false;
        }

        private void ClearSoulHome()
        {
            foreach (Transform child in _roomPositions.transform)
            {
                foreach (Transform grandChild in child.transform)
                {
                    Destroy(grandChild.gameObject);
                }
            }
            _soulHomeRooms = null;
            _furnitureFetchFinished = false;
            _roomsReady = false;
            _furnituresSet = false;
            _loadFinished = false;
            _furnitureList = null;
            _loadedRooms = null;
            _loadedRoomCount = 0;
            _pendingAvatarRooms.Clear();
            _backgroundRoom = null;
            _loadGeneration++;
        }

        private IEnumerator TrackedCoroutine(IEnumerator coroutine)
        {
            _runningCoroutines++;
            try
            {
                yield return coroutine;
            }
            finally
            {
                _runningCoroutines--;
            }
        }

        private void RunTracked(IEnumerator coroutine)
        {
            StartCoroutine(TrackedCoroutine(coroutine));
        }

        private IEnumerator WaitForLoadFinish()
        {
            yield return new WaitUntil(() => _runningCoroutines == 0);
        }

        public IEnumerator HomeLoad()
        {
            string json;
            // Get info from database. Eli pyydetään serveriltä RESTin yli klaanin huoneiden tiedot.
            if (!_ignoreServer) {
            //CoroutineWithData cd = new CoroutineWithData(this, GetSoulHomeData());
            //yield return cd.coroutine;
                yield return StartCoroutine(GetSoulHomeData(ServerManager.Instance.Clan, data => {
                    if (data != "fail")
                    {
                        json = data.ToString();
                        _soulHomeRooms = JsonUtility.FromJson<SoulHome>(json);
                    }
                    else Debug.LogWarning("Couldn't get the soulhome data from the server.");
                }));
            //Debug.Log("result is " + cd.result);
            //json = cd.result.ToString();
            }
            else //Generate random room info.
            {
                SoulHome soulHome = new SoulHome();
                soulHome.Id = 1;
                soulHome.editPermission = ClanMemberRole.Officer;
                soulHome.addRemovePermission = ClanMemberRole.Admin;
                soulHome.Room = new List<Room>();
                for(int i = 0; i< _roomAmount; i++)
                {
                    Room room = new Room();
                    room.Id = i;
                    if (_randomColour) //If using random colours.
                    {
                        room.Floor = Random.ColorHSV(0f, 1f, 1f, 1f, .3f, 1f);
                        room.Walls = Random.ColorHSV(0f, 1f, 1f, 1f, .5f, 1f);
                    }
                    else //And if not.
                    {
                        room.Floor = new Color(0.4f,0,0);
                        room.Walls = new Color(0.7f, 0, 0);
                    }
                    /*int slotRows = ((int)_roomPrefab.GetComponent<RoomData>().SlotRows);
                    int slotColumn = ((int)_roomPrefab.GetComponent<RoomData>().SlotColumns);

                    int furniture1X = Random.Range(1, slotColumn -1);
                    int furniture1Y = Random.Range(1, slotRows);
                    int furniture2X;
                    int furniture2Y;
                    while (true)
                    {
                        furniture2X = Random.Range(0, slotColumn -7);
                        furniture2Y = Random.Range(1, slotRows);
                        if ((furniture2X >= furniture1X-7 && furniture2X <= furniture1X + 1 && furniture2Y >= furniture1Y - 1 && furniture2Y <= furniture1Y + 2)) continue;
                        else break;
                    }

                    var test2 = new Furniture(i * 10 + 1, "Floorlamp_Taakka", new Vector2Int(furniture1X, furniture1Y), FurnitureSize.TwoXTwo, FurnitureSize.TwoXTwo, FurniturePlace.Floor, 10f, 15f, false);
                    room.Furnitures.Add(test2);
                    _soulHomeController.AddFurniture(test2);
                    var test3 = new Furniture(i * 10 + 2, "Sofa_Taakka", new Vector2Int(furniture2X, furniture2Y), FurnitureSize.ThreeXEight, FurnitureSize.SevenXThree, FurniturePlace.Floor, 10f, 15f, false);
                    room.Furnitures.Add(test3);
                    _soulHomeController.AddFurniture(test3);*/

                    soulHome.Room.Add(room);
                }
                while (OverFrameBudget()) yield return null;
                StartCoroutine(GetFurniture());
                yield return new WaitUntil(()=> _furnitureFetchFinished == true);
                //Debug.LogWarning("Test");
                if(_furnitureList != null)
                foreach (Furniture furniture in _furnitureList)
                {
                    if(furniture.Room >= 0 && furniture.Room < _roomAmount && furniture.Position.x >= 0 && furniture.Position.y >= 0)
                    {
                        soulHome.Room[furniture.Room].Furnitures.Add(furniture);
                    }
                }

                json = JsonUtility.ToJson(soulHome);
                _soulHomeRooms = JsonUtility.FromJson<SoulHome>(json);
            }

            //_soulHomeRooms = JsonUtility.FromJson<SoulHome>(json);
            
        }

        public IEnumerator LoadRooms()
        {
            yield return new WaitUntil(() => _soulHomeRooms != null);

            int roomCount = Mathf.Min(_soulHomeRooms.Room.Count, _roomPositions.transform.childCount);
            if (roomCount < _soulHomeRooms.Room.Count) Debug.LogError($"Soulhome has {_soulHomeRooms.Room.Count} rooms but only {roomCount} room positions.");
            _loadedRooms = new RoomData[roomCount];
            _loadedRoomCount = 0;

            // All positions are set right away so the tower has its full height, the rooms themselves are created later.
            float roomHeight = _roomPrefab.GetComponent<BoxCollider2D>().size.y;
            for (int i = 0; i < roomCount; i++)
            {
                _roomPositions.transform.GetChild(i).localPosition = new(0, i * roomHeight, 0);
            }

            // The camera starts at the bottom of the tower, so only the bottom rooms are created
            int initialRooms = Mathf.Min(Mathf.Max(_initialRoomCount, 1), roomCount);
            for (int i = 0; i < initialRooms; i++)
            {
                while (OverFrameBudget()) yield return null;
                LoadRoom(i);
            }
            SetSoulhomeHeight();
            _roomsReady = true;
        }

        private void LoadRoom(int index)
        {
            FinishRoom(index, Instantiate(_roomPrefab, _roomPositions.transform.GetChild(index)));
        }

        // Sets up a created room. Done in the same frame the room appears
        private void FinishRoom(int index, GameObject roomObject)
        {
            Room room = _soulHomeRooms.Room[index];
            if (_isometric)
            {
                roomObject.transform.Find("Floor").gameObject.GetComponent<Image>().color = room.Floor;
                roomObject.transform.Find("Wall").GetChild(0).gameObject.GetComponent<Image>().color = room.Walls;
                roomObject.transform.Find("Wall2").GetChild(0).gameObject.GetComponent<Image>().color = room.Walls;
            }

            RoomData roomData = roomObject.GetComponent<RoomData>();
            roomData.InitializeSoulHomeRoom(room, _soulHomeController, _towerCamera, index >= _soulHomeRooms.Room.Count - 1);
            _loadedRooms[index] = roomData;
            _loadedRoomCount++;

            if (index == 0)
            {
                _firstRoomBounds = roomObject.GetComponent<BoxCollider2D>().bounds;
                _towerController.RoomBounds = _firstRoomBounds;
            }
        }

        private bool IsRoomLoaded(int index) => _loadedRooms != null && index >= 0 && index < _loadedRooms.Length && _loadedRooms[index] != null;

        private bool AllRoomsLoaded => _loadedRooms != null && _loadedRoomCount >= _loadedRooms.Length && _backgroundRoom == null && _pendingAvatarRooms.Count == 0;

        /// <summary>
        /// Started when the soulhome has finished loading, runs every frame until every room and character exists.
        /// Stops when the soulhome is reloaded, and is started again in OnEnable if the window was closed before it finished.
        /// </summary>
        private IEnumerator RoomLoading()
        {
            int generation = _loadGeneration;
            while (generation == _loadGeneration && !AllRoomsLoaded)
            {
                // The view is known once the TowerController has placed the camera.
                if (_towerController.TryGetViewYRange(out float viewMin, out float viewMax)) UpdateRoomLoading(viewMin, viewMax);
                yield return null;
            }
        }

        /// <summary>
        /// One frame of RoomLoading with the world Y range the camera sees.
        /// The rooms in view that don't exist yet are created right away.
        /// Within the frame budget, the characters of new rooms are spawned one at a time and the rest of the rooms are created in the background
        /// </summary>
        private void UpdateRoomLoading(float viewMin, float viewMax)
        {
            if (!_loadFinished || _loadedRooms == null) return;

            // Starts measuring this frame's loading time, so the rooms in view below count towards the budget.
            OverFrameBudget();

            for (int i = 0; i < _loadedRooms.Length; i++)
            {
                if (IsRoomLoaded(i) || !RoomInRange(i, viewMin, viewMax)) continue;

                if (_backgroundRoom != null && _backgroundRoom.Index == i) FinishBackgroundRoomNow();
                else
                {
                    LoadRoom(i);
                    QueueAvatars(i);
                }
            }

            float viewCenter = (viewMin + viewMax) / 2;
            while (!OverFrameBudget())
            {
                if (_pendingAvatarRooms.Count > 0)
                {
                    SpawnAvatarInRoom(_pendingAvatarRooms.Dequeue());
                    continue;
                }
                // One background room at a time. Creation spread over the next frames, see InstantiateAsync.
                if (_backgroundRoom == null)
                {
                    int nextRoom = FindClosestMissingRoom(viewCenter);
                    if (nextRoom >= 0)
                    {
                        StartBackgroundRoom(nextRoom);
                        continue;
                    }
                }
                break;
            }
        }

        private void QueueAvatars(int roomIndex)
        {
            if (roomIndex >= _roomAmount) return;
            for (int j = 0; j < AvatarsPerRoom; j++) _pendingAvatarRooms.Enqueue(roomIndex);
        }

        private void StartBackgroundRoom(int index)
        {
            // InstantiateAsync places the room by world position, not relative to the parent like Instantiate does,
            // so it's given the room position's own position (the room prefab's root is at local zero).
            Transform parent = _roomPositions.transform.GetChild(index);
            BackgroundRoom backgroundRoom = new()
            {
                Index = index,
                Generation = _loadGeneration,
                Operation = InstantiateAsync(_roomPrefab, parent, parent.position, parent.rotation),
            };
            _backgroundRoom = backgroundRoom;
            backgroundRoom.Operation.completed += _ => OnBackgroundRoomCreated(backgroundRoom);
        }

        // A background room is needed before Unity has finished creating it, so it's finished in this frame.
        private void FinishBackgroundRoomNow()
        {
            BackgroundRoom backgroundRoom = _backgroundRoom;
            backgroundRoom.Operation.WaitForCompletion();
            // Normally the completed event has already run by now, this makes sure the room is set up either way.
            OnBackgroundRoomCreated(backgroundRoom);
        }

        private void OnBackgroundRoomCreated(BackgroundRoom backgroundRoom)
        {
            if (backgroundRoom.Handled) return;
            backgroundRoom.Handled = true;
            if (_backgroundRoom == backgroundRoom) _backgroundRoom = null;

            GameObject roomObject = backgroundRoom.Operation.Result[0];
            // The soulhome was reloaded (or closed) while the room was being created, so the room isn't needed anymore.
            if (this == null || backgroundRoom.Generation != _loadGeneration || IsRoomLoaded(backgroundRoom.Index))
            {
                Destroy(roomObject);
                return;
            }

            FinishRoom(backgroundRoom.Index, roomObject);
            QueueAvatars(backgroundRoom.Index);
        }

        // The missing room closest to centerY that isn't being created already, or -1 if there's none.
        private int FindClosestMissingRoom(float centerY)
        {
            if (_loadedRoomCount >= _loadedRooms.Length) return -1;

            int closestRoom = -1;
            float closestDistance = float.MaxValue;
            for (int i = 0; i < _loadedRooms.Length; i++)
            {
                if (_loadedRooms[i] != null || (_backgroundRoom != null && _backgroundRoom.Index == i)) continue;

                GetRoomRange(i, out float bottom, out float top);
                float distance = Mathf.Abs((bottom + top) / 2 - centerY);
                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    closestRoom = i;
                }
            }
            return closestRoom;
        }

        private bool RoomInRange(int index, float minY, float maxY)
        {
            GetRoomRange(index, out float bottom, out float top);
            return top >= minY && bottom <= maxY;
        }

        /// <summary>
        /// The world Y range of the room at this room position, also for rooms that aren't created yet.
        /// Every room is the same size, so it's the first room's bounds moved to the room position.
        /// </summary>
        public void GetRoomRange(int index, out float bottom, out float top)
        {
            float offset = _roomPositions.transform.GetChild(index).position.y - _roomPositions.transform.GetChild(0).position.y;
            bottom = _firstRoomBounds.min.y + offset;
            top = _firstRoomBounds.max.y + offset;
        }

        /// <summary>
        /// True when the loading has used up this frame's budget, see _frameBudgetMs. The time is measured from the first call in a frame,
        /// so call this before each loading step, like, while (OverFrameBudget()) yield return null
        /// The first call in a frame always returns false, so the loading always makes some progress.
        /// </summary>
        private bool OverFrameBudget()
        {
            if (_frameBudgetFrame != Time.frameCount)
            {
                _frameBudgetFrame = Time.frameCount;
                _frameStopwatch.Restart();
                return false;
            }
            return _frameStopwatch.Elapsed.TotalMilliseconds > _frameBudgetMs;
        }

        // A room being created in the background with InstantiateAsync.
        private class BackgroundRoom
        {
            public int Index;
            public int Generation;
            public AsyncInstantiateOperation<GameObject> Operation;
            public bool Handled;
        }

        public void SetSoulhomeHeight()
        {
            int roomNumber = _soulHomeRooms.Room.Count;
            Transform soulhomeBase = transform.Find("Square").transform;
            float roomHeight = _roomPrefab.GetComponent<BoxCollider2D>().size.y;
            soulhomeBase.localScale = new Vector2(150, roomNumber < 2? roomHeight * roomNumber + 40 : roomHeight * roomNumber + 20);
            soulhomeBase.localPosition = new Vector2(0, soulhomeBase.localScale.y/2 -10);
            _towerController.SetCameraBounds();
        }

        public class CoroutineWithData
        {
            public Coroutine coroutine { get; private set; }
            public object result;
            private IEnumerator target;

            public CoroutineWithData(MonoBehaviour owner, IEnumerator target)
            {
                this.target = target;
                this.coroutine = owner.StartCoroutine(Run());
            }

            private IEnumerator Run()
            {
                while (target.MoveNext())
                {
                    result = target.Current;
                    yield return result;
                }
            }
        }

        private IEnumerator GetSoulHomeData(ServerClan clan, Action<string> callback)
        {
            yield return StartCoroutine(WebRequests.Get(SERVER_ADDRESS+"?search=_id=\"" + clan._id + "\"", ServerManager.Instance.AccessToken, request =>
            {
                if (request.result == UnityWebRequest.Result.Success)
                {
                    callback(request.downloadHandler.text);
                }
                else
                {
                    callback("fail");
                }
            }));
        }

        private IEnumerator GetFurniture()
        {
            var store = Storefront.Get();
            List<ClanFurniture> clanFurnitureList = null;
            store.GetPlayerData(ServerManager.Instance.Player?.uniqueIdentifier, playerData =>
            {
                if (playerData == null || !playerData.HasClanId)
                {
                    clanFurnitureList = new List<ClanFurniture>();
                    store.GetDefaultFurniture(p => clanFurnitureList = p);
                    //return;
                }
                else
                {
                    store.GetClanData(playerData.ClanId, clanData =>
                    {
                        clanFurnitureList = clanData?.Inventory.Furniture ?? new List<ClanFurniture>();
                    });
                }
            });
            yield return new WaitUntil(() => clanFurnitureList != null);

            // Create furniture list for UI.
            List<Furniture> items = new List<Furniture>();
            if (clanFurnitureList.Count == 0)
            {
                _furnitureFetchFinished = true;
                yield break;
            }

            // Find actual furniture pieces for the UI.
            ReadOnlyCollection<GameFurniture> allItems = null;
            yield return store.GetAllGameFurnitureYield(result => allItems = result);
            foreach (var clanFurniture in clanFurnitureList)
            {
                while (OverFrameBudget()) yield return null;
                var gameFurnitureId = clanFurniture.GameFurnitureName;
                var furniture = allItems.FirstOrDefault(x => x.Name == gameFurnitureId);
                if (furniture == null)
                {
                    continue;
                }
                Furniture storageFurniture = new(clanFurniture, furniture/*, _furnitureReference.GetFurnitureInfo(clanFurniture.GameFurnitureName)*/);
                items.Add(storageFurniture);
            }
            _furnitureList = items;
            _furnitureFetchFinished = true;
        }

        public IEnumerator LoadFurniture()
        {
            yield return new WaitUntil(() => _roomsReady);
            if (_ignoreFurniture)
            {
                var store = Storefront.Get();
                ReadOnlyCollection<GameFurniture> allItems = null;
                yield return store.GetAllGameFurnitureYield(result => allItems = result);

                int i = 0;
                int j;
                while (i < 2)
                {
                    j = 1;
                    foreach(GameFurniture furniture in allItems)
                    {
                        while (OverFrameBudget()) yield return null;
                        Furniture storageFurniture = new(new(i*1000+j.ToString(), furniture.Name), furniture);
                        _soulHomeController.AddFurniture(storageFurniture);
                        j++;
                    }
                    i++;
                }
            }
            else
            {
                if(_furnitureList != null)
                foreach (Furniture furniture in _furnitureList)
                {
                    _soulHomeController.AddFurniture(furniture);
                }
            }
                _trayHandler.InitializeTray();
            _furnituresSet = true;
        }

        public IEnumerator SpawnAvatar()
        {
            yield return new WaitUntil(() => _furnituresSet);
            yield return new WaitUntil(() => _clanPlayerFetcher.PlayersLoaded);

            for (int i = 0; i < _roomAmount; i++)
            {
                // The characters of the rooms that aren't created yet are spawned after the room, see UpdateRoomLoading.
                if (!IsRoomLoaded(i)) continue;

                for (int j = 0; j < AvatarsPerRoom; j++)
                {
                    while (OverFrameBudget()) yield return null;
                    SpawnAvatarInRoom(i);
                }
            }
            _loadFinished = true;
            // Not tracked like the coroutines above, the soulhome counts as loaded while the rest of the rooms are created.
            StartCoroutine(RoomLoading());
        }

        // Room i has the characters of player i.
        private void SpawnAvatarInRoom(int roomIndex)
        {
            GameObject avatarObject = Instantiate(_avatarPlaceholder, _loadedRooms[roomIndex].transform);
            avatarObject.GetComponent<SoulHomeAvatarController>().InitializeAvatar(_clanPlayerFetcher.Players[roomIndex], _clanPlayerFetcher);
        }

    }
}
