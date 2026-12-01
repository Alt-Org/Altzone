using UnityEngine;

using MenuUi.Scripts.Signals;
using System.Collections.Generic;
using Altzone.Scripts.Model.Poco.Game;
using MenuUi.Scripts.UIScaling;
using MenuUi.Scripts.SwipeNavigation;
using UnityEngine.UI;
using Altzone.Scripts.ModelV2;
using System.Collections;
using Altzone.Scripts.ReferenceSheets;

namespace MenuUi.Scripts.CharacterGallery
{
    /// <summary>
    /// Handles the functionality for character gallery editing popup.
    /// Note: it's important that the prefab is active at first so Awake triggers to connect SignalBus event.
    /// </summary>
    public class EditingPopup : MonoBehaviour
    {
        [SerializeField] private GalleryView _galleryView;
        [SerializeField] private GameObject _popup;
        private SwipeUI _swipe;
        private RectTransform _rectTransform;
        private bool _charactersUpdated = false;

        // Array of character slots in selected grid
        [SerializeField] private SelectedCharacterEditingSlot[] _selectedCharacterSlots;

        [SerializeField] private BlinkingFrame[] _blinkingFrames;

        [SerializeField] private bool _inDefenceGalleryView;

        //[SerializeField] private Button _removeCharacterButton;


        // Which selected slot is currently active
        private int _activeSlotIndex = 0;

        private bool _openedFromLoadout = false;
        private int _currentLoadoutIndex = -1;


        [SerializeField] private Button _leftArrow;
        [SerializeField] private Button _rightArrow;

        [SerializeField] private List<Button> _dotsList = new List<Button>();

        [SerializeField] private int _currentLoadOut = 1;
        private int _amountOfLoadouts = 3;

        [SerializeField] private LoadoutRowController _loadoutController;

        [Header("Gradient Override")]
        [SerializeField] private bool _gradientOverride = false;
        [SerializeField] private Color _emptySlotBgColor = new Color32(140, 166, 176, 255);      // Grey prime color (#8CA6B0)
        [SerializeField] private Color _emptySlotAltColor = new Color32(180, 200, 208, 255);     // Lighter highlight color (#B4C8D0)
        [SerializeField] private Color _emptySlotDeepColor = new Color32(94, 118, 128, 255);     // Darker background color (#5E7680)

        private readonly Dictionary<CharacterClassType, Sprite> _classBgSprites = new();
        private Sprite _emptySlotBgSprite;

        private void Awake()
        {
            _swipe = FindObjectOfType<SwipeUI>();
            if (_swipe) _swipe.OnCurrentPageChanged += ClosePopup;

            if (_inDefenceGalleryView) _popup.SetActive(true);
            else if (_popup.activeSelf) _popup.SetActive(false);

            _galleryView.OnGalleryCharactersSet += SetCharacters;
            _galleryView.OnFilterChanged += HandleFilterChanged;
            SignalBus.OnDefenceGalleryEditPanelRequested += OpenPopupFromSelected;
            SignalBus.OnDefenceGalleryEditPanelRequestedForLoadout += OpenPopupFromLoadout;

            for (int i = 0; i < _selectedCharacterSlots.Length; i++)
            {
                _selectedCharacterSlots[i].SlotIndex = i;
                _selectedCharacterSlots[i].OnSlotPressed += HandleSlotPressed;
            }

            ApplyEmptySlotGradients();

            _amountOfLoadouts = _dotsList.Count;
            if (_leftArrow) _leftArrow.onClick.AddListener(PressArrowLeft);
            if (_rightArrow) _rightArrow.onClick.AddListener(PressArrowRight);

            //if (_removeCharacterButton != null)
            //{
            //    _removeCharacterButton.onClick.AddListener(RemoveActiveSlotCharacter);
            //}

            if (_inDefenceGalleryView)
            {
                _charactersUpdated = false;

                SetActiveSlot(-1);
            }

        }

        private void OnEnable()
        {
            if (_rectTransform == null) _rectTransform = GetComponent<RectTransform>();

            //_rectTransform.anchorMin = new Vector2(0, PanelScaler.CalculateBottomPanelHeight());
            //_rectTransform.anchorMax = new Vector2(1, 1 - (PanelScaler.CalculateTopPanelHeight() + PanelScaler.CalculateUnsafeAreaHeight()));
        }

        private void OnDestroy()
        {
            _galleryView.OnGalleryCharactersSet -= SetCharacters;
            _galleryView.OnFilterChanged -= HandleFilterChanged;
            SignalBus.OnDefenceGalleryEditPanelRequested -= OpenPopupFromSelected;
            SignalBus.OnDefenceGalleryEditPanelRequestedForLoadout -= OpenPopupFromLoadout;


            foreach (SelectedCharacterEditingSlot slot in _selectedCharacterSlots)
            {
                slot.OnSlotPressed -= HandleSlotPressed;
            }

            if (_swipe) _swipe.OnCurrentPageChanged -= ClosePopup;

            //if (_removeCharacterButton != null)
            //{
            //    _removeCharacterButton.onClick.RemoveListener(RemoveActiveSlotCharacter);
            //}

        }

        private void OnDisable()
        {
            ClosePopup();
        }

        /// <summary>
        /// Open selected defence characters editing popup.
        /// </summary>
        public void OpenPopup()
        {
            _charactersUpdated = false;
            _popup.SetActive(true);

            SetActiveSlot(0);
        }


        /// <summary>
        /// Close selected defence characters editing popup.
        /// </summary>
        public void ClosePopup()
        {
            StopAllBlinking();

            if (!_inDefenceGalleryView) _popup.SetActive(false);
            _openedFromLoadout = false;
            _currentLoadoutIndex = -1;
            if (_charactersUpdated) SignalBus.OnReloadCharacterGalleryRequestedSignal();
        }


        private void SetCharacters(CustomCharacter[] selectedCharacters)
        {
            for (int i = 0; i < _selectedCharacterSlots.Length; i++)
            {
                _selectedCharacterSlots[i].SelectedCharacter = null;

                if (_selectedCharacterSlots[i].BattleView != null)
                    _selectedCharacterSlots[i].BattleView.SetEmpty();

            }

            // Going through every character slot in the gallery to see which ones are selected
            foreach (CharacterSlot slot in _galleryView.CharacterSlots)
            {
                // Setting slot as editable and adding listeners
                slot.SetEditable(true);
                slot.OnSlotPressed -= HandleSlotPressed;
                slot.OnSlotPressed += HandleSlotPressed;

                // Changing parent and setting selected visuals for the selected characters
                for (int i = 0; i < _selectedCharacterSlots.Length; i++)
                {
                    if (selectedCharacters[i] == null) continue;
                    if (selectedCharacters[i].Id == slot.Id)
                    {
                        _selectedCharacterSlots[i].SelectedCharacter = slot.Character;
                        UpdateSlotBattleView(_selectedCharacterSlots[i], slot.Character.Id);
                    }
                }
            }
            RefreshGalleryUsedVisuals();
        }

        private void ApplyEmptySlotGradients()
        {
            if (!_gradientOverride) return;

            if (_emptySlotBgSprite == null)
            {
                _emptySlotBgSprite = ThreeColorGradient.GenerateGradient(
                    _emptySlotBgColor,
                    _emptySlotAltColor,
                    _emptySlotDeepColor
                );
                _emptySlotBgSprite = RoundSpriteCorners(_emptySlotBgSprite);
            }

            for (int i = 0; i < _selectedCharacterSlots.Length; i++)
            {
                if (_selectedCharacterSlots[i] != null)
                    _selectedCharacterSlots[i].SetEmptyGradientOverride(_emptySlotBgSprite);
            }
        }

        private void UpdateSlotBattleView(SelectedCharacterEditingSlot slot, CharacterID charId)
        {
            if (slot == null || slot.BattleView == null) return;

            var proto = PlayerCharacterPrototypes.GetCharacter(((int)charId).ToString());
            if (proto == null) return;

            slot.BattleView.SetInfo(proto.GalleryHeadImage, charId);

            if (_gradientOverride)
            {
                CharacterClassType classType = CustomCharacter.GetClass(charId);

                if (!_classBgSprites.TryGetValue(classType, out Sprite bgImage))
                {
                    Color bgColor = ClassReference.Instance.GetColor(classType);
                    Color bgAltColor = ClassReference.Instance.GetAlternativeColor(classType);
                    Color bgDeepColor = ClassReference.Instance.GetDeepColor(classType);

                    bgImage = ThreeColorGradient.GenerateGradient(bgColor, bgAltColor, bgDeepColor);
                    bgImage = RoundSpriteCorners(bgImage);
                    _classBgSprites.Add(classType, bgImage);
                }

                slot.BattleView.GradientOverride(bgImage);
            }
        }


        private void HandleSlotPressed(SlotBase pressedSlot)
        {
            // Checking if player pressed selected character slot
            SelectedCharacterEditingSlot selectedCharacterSlot = pressedSlot as SelectedCharacterEditingSlot;
            if (selectedCharacterSlot != null)
            {
                SetActiveSlot(selectedCharacterSlot.SlotIndex);
                return;
            }


            // Checking if the pressed slot is a CharacterSlot
            CharacterSlot characterSlot = pressedSlot as CharacterSlot;
            if (characterSlot == null) return;

            if (_activeSlotIndex < 0 && _inDefenceGalleryView)
            {
                SignalBus.OnDefenceGalleryStatPopupRequestedSignal(characterSlot.Id);
                return;
            }
            SelectedCharacterEditingSlot prevSlot = null;
            // If clicked character is already selected, remove it from its slot
            for (int i = 0; i < _selectedCharacterSlots.Length; i++)
            {
                var selected = _selectedCharacterSlots[i].SelectedCharacter;
                if (selected != null && selected.Id == characterSlot.Character.Id)
                {
               
                    RemoveCharacterFromSpecificSlot(i);
                    RefreshGalleryUsedVisuals();
                    if (_activeSlotIndex == i)
                    {
                        SetActiveSlot(_selectedCharacterSlots[i].SlotIndex);
                        return;
                    }
                    prevSlot = _selectedCharacterSlots[i];
                    break;
                }
            }

            SelectedCharacterEditingSlot targetSlot = _selectedCharacterSlots[_activeSlotIndex];
            if (targetSlot == null) return;

            if (targetSlot.SelectedCharacter != null)
            {
                targetSlot.SelectedCharacter.ReturnToOriginalSlot();

                //if (targetSlot.SelectedCharacter.OriginalSlot != null)
                //{
                //    targetSlot.SelectedCharacter.OriginalSlot.gameObject.SetActive(true);
                //}

                if (prevSlot != null) prevSlot.SelectedCharacter = targetSlot.SelectedCharacter;
                targetSlot.SelectedCharacter = null;

                // Clear battle-style visuals when removing old selection
                if (targetSlot.BattleView != null)
                    targetSlot.BattleView.SetEmpty();

                if (_openedFromLoadout)
                {
                    if(prevSlot != null) SignalBus.OnLoadoutDefenceCharacterChangedSignal(prevSlot.SelectedCharacter.Id, prevSlot.SlotIndex, _currentLoadoutIndex);
                    SignalBus.OnLoadoutDefenceCharacterChangedSignal(CharacterID.None, targetSlot.SlotIndex, _currentLoadoutIndex);
                }
                else
                {
                    if (prevSlot != null) SignalBus.OnSelectedDefenceCharacterChangedSignal(prevSlot.SelectedCharacter.Id, prevSlot.SlotIndex);
                    SignalBus.OnSelectedDefenceCharacterChangedSignal(CharacterID.None, targetSlot.SlotIndex);
                }

            }

            targetSlot.SelectedCharacter = characterSlot.Character;

            // Update battle-style visuals for the new selection
            UpdateSlotBattleView(targetSlot, characterSlot.Character.Id);
            if (prevSlot != null && prevSlot.SelectedCharacter != null)
            {
                UpdateSlotBattleView(prevSlot, prevSlot.SelectedCharacter.Id);
            }

            if (_openedFromLoadout)
            {
                SignalBus.OnLoadoutDefenceCharacterChangedSignal(characterSlot.Character.Id, targetSlot.SlotIndex, _currentLoadoutIndex);
            }
            else
            {
                SignalBus.OnSelectedDefenceCharacterChangedSignal(characterSlot.Character.Id, targetSlot.SlotIndex);
            }

            _charactersUpdated = true;

            if (_inDefenceGalleryView) { int checkingvalue = -1;

                for (int i = _activeSlotIndex; i < _selectedCharacterSlots.Length; ++i)
                {
                    if (_selectedCharacterSlots[i].SelectedCharacter == null) checkingvalue = i;
                }

                if (checkingvalue == -1)
                    for (int i = 0; i < _activeSlotIndex; i++)
                    {
                        if (_selectedCharacterSlots[i].SelectedCharacter == null) checkingvalue = i;
                    }

                SetActiveSlot(checkingvalue);
            }
            else SetActiveSlot((_activeSlotIndex + 1) % _selectedCharacterSlots.Length);

            RefreshGalleryUsedVisuals();
        }



        private void HandleFilterChanged() // Ensuring the selected character's slots are still hidden even though filter changed
        {
            //foreach (SelectedCharacterEditingSlot slot in _selectedCharacterSlots)
            //{
            //    if (slot.SelectedCharacter == null) continue;

            //    if (slot.SelectedCharacter.OriginalSlot.gameObject.activeSelf)
            //    {
            //        slot.SelectedCharacter.OriginalSlot.gameObject.SetActive(false);
            //    }
            //}
            RefreshGalleryUsedVisuals();
        }
        private void OpenPopupFromSelected()
        {
            if (!gameObject.activeInHierarchy) return;
            _openedFromLoadout = false;
            _currentLoadoutIndex = -1;
            OpenPopup();
        }

        private void OpenPopupFromLoadout(int loadoutIndex)
        {
            if (!gameObject.activeInHierarchy) return;
            _openedFromLoadout = true;
            _currentLoadoutIndex = loadoutIndex;
            OpenPopup();
        }

        private void SetActiveSlot(int index)
        {
            if (!_popup.activeInHierarchy) return;

            _activeSlotIndex = Mathf.Clamp(index, -1, _selectedCharacterSlots.Length - 1);

            if (_blinkingFrames == null || _blinkingFrames.Length == 0) return;

            for (int i = 0; i < _blinkingFrames.Length; i++)
            {
                if (_blinkingFrames[i] == null) continue;

                if (i == _activeSlotIndex)
                    _blinkingFrames[i].StartBlinking();
                else
                    _blinkingFrames[i].StopBlinking();
            }

        }

        private void StopAllBlinking()
        {
            if (_blinkingFrames == null) return;

            for (int i = 0; i < _blinkingFrames.Length; i++)
            {
                if (_blinkingFrames[i] != null)
                    _blinkingFrames[i].StopBlinking();
            }
        }

        //public void RemoveActiveSlotCharacter()
        //{
        //    if (_activeSlotIndex < 0 || _activeSlotIndex >= _selectedCharacterSlots.Length)
        //        return;

        //    SelectedCharacterEditingSlot slot = _selectedCharacterSlots[_activeSlotIndex];
        //    if (slot == null || slot.SelectedCharacter == null)
        //        return;

        //    slot.SelectedCharacter.ReturnToOriginalSlot();
        //    slot.SelectedCharacter = null;

        //    if (_openedFromLoadout)
        //    {
        //        SignalBus.OnLoadoutDefenceCharacterChangedSignal(
        //            CharacterID.None,
        //            slot.SlotIndex,
        //            _currentLoadoutIndex);
        //    }
        //    else
        //    {
        //        SignalBus.OnSelectedDefenceCharacterChangedSignal(
        //            CharacterID.None,
        //            slot.SlotIndex);
        //    }

        //    if (slot.BattleView != null)
        //        slot.BattleView.SetEmpty();

        //    _charactersUpdated = true;
        //    RefreshGalleryUsedVisuals();
        //}

        /// <summary>
        /// Determines which gallery characters are currently in use by the selected slots
        /// and updates their state accordingly.
        /// This method contains the selection logic only, it decides which characters are "used"
        /// </summary>
        private void RefreshGalleryUsedVisuals()
        {
            foreach (CharacterSlot slot in _galleryView.CharacterSlots)
            {
                if (slot == null || slot.Character == null) continue;

                bool used = false;

                
                for (int i = 0; i < _selectedCharacterSlots.Length; i++)
                {
                    var selected = _selectedCharacterSlots[i].SelectedCharacter;
                    if (selected == null) continue;

                    if (selected.Id == slot.Character.Id)
                    {
                        used = true;
                        break;
                    }
                }

                slot.IsUsed = used;
                //slot.SetEditable(!used);
                slot.Character.SetUsedVisuals(used);
            }
        }
        /// <summary>
        /// Removes the character from the specified slot index.
        /// Clears the slot, updates the battle view, and sends the appropriate signal
        /// </summary>
        private void RemoveCharacterFromSpecificSlot(int index)
        {
            if (index < 0 || index >= _selectedCharacterSlots.Length)
                return;

            var slot = _selectedCharacterSlots[index];
            if (slot == null || slot.SelectedCharacter == null)
                return;

            slot.SelectedCharacter = null;

            if (slot.BattleView != null)
                slot.BattleView.SetEmpty();

            if (_openedFromLoadout)
            {
                SignalBus.OnLoadoutDefenceCharacterChangedSignal(
                    CharacterID.None,
                    slot.SlotIndex,
                    _currentLoadoutIndex);
            }
            else
            {
                SignalBus.OnSelectedDefenceCharacterChangedSignal(
                    CharacterID.None,
                    slot.SlotIndex);
            }

            _charactersUpdated = true;
        }



        /// <summary>
        /// Rotates the selected loadout backwards once
        /// </summary>
        public void PressArrowLeft()
        {
            if (_currentLoadOut > 1)
            {  _currentLoadOut--;  }
            else
            {  _currentLoadOut = _amountOfLoadouts;  }

            ChangeDots();

            _loadoutController.ChangeLoadOutInGallery(_currentLoadOut);
        }

        /// <summary>
        /// Rotates the selected loadout forwards once
        /// </summary>
        public void PressArrowRight()
        {
            if (_currentLoadOut < _amountOfLoadouts)
            {  _currentLoadOut++;  }
            else
            {  _currentLoadOut = 1;  }

            ChangeDots();

            _loadoutController.ChangeLoadOutInGallery(_currentLoadOut);
        }

        /// <summary>
        /// Update the dots under loadout
        /// </summary>
        private void ChangeDots()
        {
            foreach (Button dot in _dotsList)
            {
                dot.interactable = false;
            }
            Debug.Log(_currentLoadOut - 1);
            _dotsList[_currentLoadOut - 1].interactable = true;
        }

        private static Sprite RoundSpriteCorners(Sprite sprite, float radiusRatio = 0.19f)
        {
            if (sprite == null || sprite.texture == null) return sprite;

            Texture2D srcTex = sprite.texture;
            if (!srcTex.isReadable) return sprite;

            const int size = 256;
            float radius = size * radiusRatio;

            Texture2D roundedTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            roundedTex.wrapMode = TextureWrapMode.Clamp;

            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size;
                Color rowColor = srcTex.GetPixelBilinear(0.5f, v);

                float dy = 0f;
                if (y < radius) dy = radius - (y + 0.5f);
                else if (y >= size - radius) dy = (y + 0.5f) - (size - radius);

                for (int x = 0; x < size; x++)
                {
                    float dx = 0f;
                    if (x < radius) dx = radius - (x + 0.5f);
                    else if (x >= size - radius) dx = (x + 0.5f) - (size - radius);

                    Color c = rowColor;
                    if (dx > 0f && dy > 0f)
                    {
                        float dist = Mathf.Sqrt(dx * dx + dy * dy);
                        float alpha = Mathf.Clamp01(radius + 0.5f - dist);
                        c.a *= alpha;
                    }

                    pixels[y * size + x] = c;
                }
            }

            roundedTex.SetPixels(pixels);
            roundedTex.Apply();

            Destroy(srcTex);

            return Sprite.Create(roundedTex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
