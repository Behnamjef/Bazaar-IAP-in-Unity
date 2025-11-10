using System;
using System.Collections;
using System.Collections.Generic;
using Bazaar.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using System.IO;
using System.Linq;
using DG.Tweening; // Optional: For animations (requires DOTween package)

public class UIManager : MonoBehaviour
{
    [Header("UI Elements")]
    [SerializeField] private Button _initButton;
    [SerializeField] private Button _purchaseButton;
    [SerializeField] private Button _consumeButton;
    [SerializeField] private Button _resetButton;
    [SerializeField] private Button _showProductsButton;
    [SerializeField] private Button _showHistoryButton;
    [SerializeField] private Button _exportHistoryButton;
    [SerializeField] private Button _retryButton;
    [SerializeField] private Button _checkStatusButton;
    [SerializeField] private Button _togglePanelsButton; // New: Toggle panel visibility
    [SerializeField] private TMP_InputField _productIdInputField;
    [SerializeField] private TMP_InputField _purchaseTokenInputField;
    [SerializeField] private TextMeshProUGUI _statusText;
    [SerializeField] private TextMeshProUGUI _productListText;
    [SerializeField] private TextMeshProUGUI _historyText;
    [SerializeField] private TextMeshProUGUI _tooltipText; // New: For button tooltips
    [SerializeField] private GameObject _loadingIndicator;
    [SerializeField] private TMP_Dropdown _productIdDropdown;
    [SerializeField] private CanvasGroup _statusPanel;
    [SerializeField] private CanvasGroup _productPanel;
    [SerializeField] private CanvasGroup _historyPanel;
    [SerializeField] private ScrollRect _statusScrollRect;
    [SerializeField] private ScrollRect _productScrollRect;
    [SerializeField] private ScrollRect _historyScrollRect;
    [SerializeField] private GridLayoutGroup _buttonGrid; // New: For button layout

    [Header("UI Styling")]
    [SerializeField] private Color _validInputColor = Color.green;
    [SerializeField] private Color _invalidInputColor = Color.red;
    [SerializeField] private Color _successColor = new Color(0.2f, 0.6f, 1f); // Softer blue
    [SerializeField] private Color _hoverColor = new Color(0.8f, 0.8f, 1f); // Light blue for hover
    [SerializeField] private float _textFadeDuration = 0.5f;
    [SerializeField] private float _buttonScaleDuration = 0.2f;
    [SerializeField] private float _panelSlideDuration = 0.3f;
    [SerializeField] private Vector2 _buttonHoverScale = new Vector2(1.1f, 1.1f);

    [Header("Managers")]
    [SerializeField] private PurchaseManager _purchaseManager;

    private bool _isInitialized;
    private readonly List<string> _purchaseHistory = new List<string>();
    private string _lastFailedOperation;
    private object _lastFailedOperationArgs;
    private List<string> _availableProductIds = new List<string>();
    private bool _arePanelsVisible = true; // Track panel visibility
    private const string DefaultStatusColor = "white";
    private const int MaxStatusLines = 10;
    private const int MaxPurchaseHistory = 5;
    private const string ProductIdPattern = @"^[a-zA-Z0-9_\.]+$";
    private const string ExportFilePathPrefix = "PurchaseHistory_";

    private void Awake()
    {
        ValidateReferences();
    }

    private void Start()
    {
        InitializeUI();
        SetupButtonListeners();
        UpdateButtonInteractability(false);
        AppendStatusText("Waiting for initialization...");
        ToggleLoadingIndicator(false);
        ApplyPanelStyles();
        TogglePanels(_arePanelsVisible);
    }

    private void OnDestroy()
    {
        CleanupButtonListeners();
        DOTween.KillAll(); // Clean up all animations
    }

    private void ValidateReferences()
    {
        if (_initButton == null) Debug.LogError("InitButton is not assigned in the Inspector.");
        if (_purchaseButton == null) Debug.LogError("PurchaseButton is not assigned in the Inspector.");
        if (_consumeButton == null) Debug.LogError("ConsumeButton is not assigned in the Inspector.");
        if (_resetButton == null) Debug.LogError("ResetButton is not assigned in the Inspector.");
        if (_showProductsButton == null) Debug.LogError("ShowProductsButton is not assigned in the Inspector.");
        if (_showHistoryButton == null) Debug.LogError("ShowHistoryButton is not assigned in the Inspector.");
        if (_exportHistoryButton == null) Debug.LogError("ExportHistoryButton is not assigned in the Inspector.");
        if (_retryButton == null) Debug.LogError("RetryButton is not assigned in the Inspector.");
        if (_checkStatusButton == null) Debug.LogError("CheckStatusButton is not assigned in the Inspector.");
        if (_togglePanelsButton == null) Debug.LogError("TogglePanelsButton is not assigned in the Inspector.");
        if (_productIdInputField == null) Debug.LogError("ProductIdInputField is not assigned in the Inspector.");
        if (_purchaseTokenInputField == null) Debug.LogError("PurchaseTokenInputField is not assigned in the Inspector.");
        if (_statusText == null) Debug.LogError("StatusText is not assigned in the Inspector.");
        if (_productListText == null) Debug.LogError("ProductListText is not assigned in the Inspector.");
        if (_historyText == null) Debug.LogError("HistoryText is not assigned in the Inspector.");
        if (_tooltipText == null) Debug.LogError("TooltipText is not assigned in the Inspector.");
        if (_loadingIndicator == null) Debug.LogError("LoadingIndicator is not assigned in the Inspector.");
        if (_productIdDropdown == null) Debug.LogError("ProductIdDropdown is not assigned in the Inspector.");
        if (_statusPanel == null) Debug.LogError("StatusPanel is not assigned in the Inspector.");
        if (_productPanel == null) Debug.LogError("ProductPanel is not assigned in the Inspector.");
        if (_historyPanel == null) Debug.LogError("HistoryPanel is not assigned in the Inspector.");
        if (_statusScrollRect == null || _statusScrollRect.content == null || _statusScrollRect.viewport == null)
            Debug.LogError("StatusScrollRect is not properly configured in the Inspector.");
        if (_productScrollRect == null || _productScrollRect.content == null || _productScrollRect.viewport == null)
            Debug.LogError("ProductScrollRect is not properly configured in the Inspector.");
        if (_historyScrollRect == null || _historyScrollRect.content == null || _historyScrollRect.viewport == null)
            Debug.LogError("HistoryScrollRect is not properly configured in the Inspector.");
        if (_buttonGrid == null) Debug.LogError("ButtonGrid is not assigned in the Inspector.");
        if (_purchaseManager == null) Debug.LogError("PurchaseManager is not assigned in the Inspector.");
    }

    private void InitializeUI()
    {
        _productIdInputField.text = string.Empty;
        _purchaseTokenInputField.text = string.Empty;
        _statusText.text = string.Empty;
        _productListText.text = "No products loaded.";
        _historyText.text = "No purchase history.";
        _productIdDropdown.ClearOptions();
        _productIdDropdown.gameObject.SetActive(false);
        if (_productIdInputField.placeholder != null && _productIdInputField.placeholder.GetComponent<TextMeshProUGUI>() != null)
            _productIdInputField.placeholder.GetComponent<TextMeshProUGUI>().text = "Enter product ID...";
        if (_purchaseTokenInputField.placeholder != null && _purchaseTokenInputField.placeholder.GetComponent<TextMeshProUGUI>() != null)
            _purchaseTokenInputField.placeholder.GetComponent<TextMeshProUGUI>().text = "Enter purchase token...";
        _tooltipText.text = string.Empty;
        UpdateInputFieldColor(_productIdInputField, true);
        UpdateInputFieldColor(_purchaseTokenInputField, true);
    }

    private void SetupButtonListeners()
    {
        _initButton.onClick.AddListener(OnInitButtonClick);
        _purchaseButton.onClick.AddListener(OnPurchaseButtonClick);
        _consumeButton.onClick.AddListener(OnConsumeButtonClick);
        _resetButton.onClick.AddListener(OnResetButtonClick);
        _showProductsButton.onClick.AddListener(OnShowProductsButtonClick);
        _showHistoryButton.onClick.AddListener(OnShowHistoryButtonClick);
        _exportHistoryButton.onClick.AddListener(OnExportHistoryButtonClick);
        _retryButton.onClick.AddListener(OnRetryButtonClick);
        _checkStatusButton.onClick.AddListener(OnCheckStatusButtonClick);
        _togglePanelsButton.onClick.AddListener(OnTogglePanelsButtonClick);
        _productIdInputField.onValueChanged.AddListener(OnProductIdInputChanged);
        _productIdDropdown.onValueChanged.AddListener(index =>
        {
            if (_productIdDropdown.options != null && index >= 0 && index < _productIdDropdown.options.Count)
            {
                _productIdInputField.text = _productIdDropdown.options[index].text;
                _productIdDropdown.gameObject.SetActive(false);
                UpdateInputFieldColor(_productIdInputField, ValidateProductId(_productIdInputField.text));
            }
        });

        // Add hover effects
        SetupButtonHoverEffect(_initButton, "Initialize the purchase system");
        SetupButtonHoverEffect(_purchaseButton, "Purchase a product");
        SetupButtonHoverEffect(_consumeButton, "Consume a purchase token");
        SetupButtonHoverEffect(_resetButton, "Reset the UI");
        SetupButtonHoverEffect(_showProductsButton, "Show available products");
        SetupButtonHoverEffect(_showHistoryButton, "Show purchase history");
        SetupButtonHoverEffect(_exportHistoryButton, "Export purchase history to file");
        SetupButtonHoverEffect(_retryButton, "Retry the last failed operation");
        SetupButtonHoverEffect(_checkStatusButton, "Check purchase token status");
        SetupButtonHoverEffect(_togglePanelsButton, "Toggle panel visibility");
    }

    private void CleanupButtonListeners()
    {
        _initButton?.onClick.RemoveListener(OnInitButtonClick);
        _purchaseButton?.onClick.RemoveListener(OnPurchaseButtonClick);
        _consumeButton?.onClick.RemoveListener(OnConsumeButtonClick);
        _resetButton?.onClick.RemoveListener(OnResetButtonClick);
        _showProductsButton?.onClick.RemoveListener(OnShowProductsButtonClick);
        _showHistoryButton?.onClick.RemoveListener(OnShowHistoryButtonClick);
        _exportHistoryButton?.onClick.RemoveListener(OnExportHistoryButtonClick);
        _retryButton?.onClick.RemoveListener(OnRetryButtonClick);
        _checkStatusButton?.onClick.RemoveListener(OnCheckStatusButtonClick);
        _togglePanelsButton?.onClick.RemoveListener(OnTogglePanelsButtonClick);
        _productIdInputField?.onValueChanged.RemoveListener(OnProductIdInputChanged);
        _productIdDropdown?.onValueChanged.RemoveAllListeners();
    }

    private async void OnInitButtonClick()
    {
        if (_isInitialized)
        {
            AppendStatusText("Already initialized.", "yellow");
            return;
        }

        AppendStatusText("Initializing...");
        ToggleLoadingIndicator(true);
        try
        {
            var isSuccess = await _purchaseManager.Init();
            if (!isSuccess)
            {
                AppendStatusText("Initialization failed!", "red");
                _lastFailedOperation = nameof(OnInitButtonClick);
                _lastFailedOperationArgs = null;
                return;
            }

            AppendStatusText("Initialization successful.", _successColor.ToHex());
            _isInitialized = true;
            await UpdateProductIdAutoComplete();
            UpdateButtonInteractability(true);
        }
        catch (Exception ex)
        {
            AppendStatusText($"Initialization error: {ex.Message}", "red");
            _lastFailedOperation = nameof(OnInitButtonClick);
            _lastFailedOperationArgs = null;
        }
        finally
        {
            ToggleLoadingIndicator(false);
        }
    }

    private async void OnPurchaseButtonClick()
    {
        string productId = _productIdInputField.text.Trim();
        if (!ValidateProductId(productId))
        {
            UpdateInputFieldColor(_productIdInputField, false);
            return;
        }

        AppendStatusText($"Purchasing item {productId}...");
        ToggleLoadingIndicator(true);
        try
        {
            var result = await _purchaseManager.Purchase(productId);
            if (result.status != Status.Success)
            {
                AppendStatusText($"Purchase failed: {result.message}", "red");
                _lastFailedOperation = nameof(OnPurchaseButtonClick);
                _lastFailedOperationArgs = productId;
                return;
            }

            AppendStatusText("Purchase successful.", _successColor.ToHex());
            string purchaseToken = result.data?.purchaseToken ?? string.Empty;
            _purchaseTokenInputField.text = purchaseToken;
            UpdateInputFieldColor(_purchaseTokenInputField, !string.IsNullOrEmpty(purchaseToken));
            LogPurchase(purchaseToken);
        }
        catch (Exception ex)
        {
            AppendStatusText($"Purchase error: {ex.Message}", "red");
            _lastFailedOperation = nameof(OnPurchaseButtonClick);
            _lastFailedOperationArgs = productId;
        }
        finally
        {
            ToggleLoadingIndicator(false);
        }
    }

    private async void OnConsumeButtonClick()
    {
        string purchaseToken = _purchaseTokenInputField.text.Trim();
        if (string.IsNullOrEmpty(purchaseToken))
        {
            AppendStatusText("Purchase token cannot be empty.", "red");
            UpdateInputFieldColor(_purchaseTokenInputField, false);
            return;
        }

        AppendStatusText($"Consuming token {purchaseToken}...");
        ToggleLoadingIndicator(true);
        try
        {
            var result = await _purchaseManager.Consume(purchaseToken);
            if (result.status != Status.Success)
            {
                AppendStatusText($"Consume failed: {result.message}", "red");
                _lastFailedOperation = nameof(OnConsumeButtonClick);
                _lastFailedOperationArgs = purchaseToken;
                return;
            }

            AppendStatusText("Consume successful.", _successColor.ToHex());
            _purchaseTokenInputField.text = string.Empty;
            UpdateInputFieldColor(_purchaseTokenInputField, true);
        }
        catch (Exception ex)
        {
            AppendStatusText($"Consume error: {ex.Message}", "red");
            _lastFailedOperation = nameof(OnConsumeButtonClick);
            _lastFailedOperationArgs = purchaseToken;
        }
        finally
        {
            ToggleLoadingIndicator(false);
        }
    }

    private void OnResetButtonClick()
    {
        AppendStatusText("Resetting UI...");
        _isInitialized = false;
        InitializeUI();
        _purchaseHistory.Clear();
        _lastFailedOperation = null;
        _lastFailedOperationArgs = null;
        _availableProductIds.Clear();
        UpdateButtonInteractability(false);
        AppendStatusText("UI reset complete.", _successColor.ToHex());
    }

    private async void OnShowProductsButtonClick()
    {
        if (!_isInitialized)
        {
            AppendStatusText("Please initialize the system first.", "yellow");
            return;
        }

        AppendStatusText("Fetching product list...");
        TogglePanel(_productPanel, true);
        ToggleLoadingIndicator(true);
        try
        {
            var products = await _purchaseManager.GetProductsAsync();
            if (products == null || products.Count == 0)
            {
                _productListText.text = "No products available.";
                AppendStatusText("No products found.", "yellow");
                return;
            }

            var productList = string.Join("\n", products.ConvertAll(p => $"{p.Id}: {p.Name} - {p.Price}"));
            _productListText.text = productList;
            AppendStatusText("Product list updated.", _successColor.ToHex());
            await UpdateProductIdAutoComplete();
            if (_productScrollRect != null)
                _productScrollRect.normalizedPosition = new Vector2(0, 1);
        }
        catch (Exception ex)
        {
            AppendStatusText($"Error fetching products: {ex.Message}", "red");
            _productListText.text = "Failed to load products.";
        }
        finally
        {
            ToggleLoadingIndicator(false);
        }
    }

    private void OnShowHistoryButtonClick()
    {
        if (_purchaseHistory.Count == 0)
        {
            _historyText.text = "No purchase history.";
            AppendStatusText("No purchase history available.", "yellow");
            return;
        }

        _historyText.text = string.Join("\n", _purchaseHistory);
        TogglePanel(_historyPanel, true);
        AppendStatusText("Purchase history displayed.", _successColor.ToHex());
    }

    private void OnExportHistoryButtonClick()
    {
        if (_purchaseHistory.Count == 0)
        {
            AppendStatusText("No purchase history to export.", "yellow");
            return;
        }

        try
        {
            string timestamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");
            string exportPath = Path.Combine(Application.persistentDataPath, $"{ExportFilePathPrefix}{timestamp}.txt");
            File.WriteAllLines(exportPath, _purchaseHistory);
            AppendStatusText($"Purchase history exported to {exportPath}.", _successColor.ToHex());
        }
        catch (Exception ex)
        {
            AppendStatusText($"Export failed: {ex.Message}", "red");
        }
    }

    private async void OnRetryButtonClick()
    {
        if (string.IsNullOrEmpty(_lastFailedOperation))
        {
            AppendStatusText("No failed operation to retry.", "yellow");
            return;
        }

        AppendStatusText($"Retrying {_lastFailedOperation}...");
        ToggleLoadingIndicator(true);
        try
        {
            switch (_lastFailedOperation)
            {
                case nameof(OnInitButtonClick):
                    OnInitButtonClick();
                    break;
                case nameof(OnPurchaseButtonClick):
                    if (_lastFailedOperationArgs is string productId)
                    {
                        _productIdInputField.text = productId;
                        OnPurchaseButtonClick();
                    }
                    break;
                case nameof(OnConsumeButtonClick):
                    if (_lastFailedOperationArgs is string purchaseToken)
                    {
                        _purchaseTokenInputField.text = purchaseToken;
                        OnConsumeButtonClick();
                    }
                    break;
                default:
                    AppendStatusText("Unknown operation to retry.", "red");
                    break;
            }
        }
        catch (Exception ex)
        {
            AppendStatusText($"Retry failed: {ex.Message}", "red");
        }
        finally
        {
            ToggleLoadingIndicator(false);
        }
    }

    private async void OnCheckStatusButtonClick()
    {
        if (!_isInitialized)
        {
            AppendStatusText("Please initialize the system first.", "yellow");
            return;
        }

        string purchaseToken = _purchaseTokenInputField.text.Trim();
        if (string.IsNullOrEmpty(purchaseToken))
        {
            AppendStatusText("Purchase token cannot be empty.", "red");
            UpdateInputFieldColor(_purchaseTokenInputField, false);
            return;
        }

        AppendStatusText($"Checking status for token {purchaseToken}...");
        ToggleLoadingIndicator(true);
        try
        {
            var status = await _purchaseManager.CheckPurchaseStatusAsync(purchaseToken);
            AppendStatusText($"Purchase status: {status}", _successColor.ToHex());
        }
        catch (Exception ex)
        {
            AppendStatusText($"Status check error: {ex.Message}", "red");
        }
        finally
        {
            ToggleLoadingIndicator(false);
        }
    }

    private void OnTogglePanelsButtonClick()
    {
        _arePanelsVisible = !_arePanelsVisible;
        TogglePanels(_arePanelsVisible);
        AppendStatusText(_arePanelsVisible ? "Panels shown." : "Panels hidden.", _successColor.ToHex());
    }

    private void OnProductIdInputChanged(string input)
    {
        if (!_isInitialized || _availableProductIds.Count == 0)
        {
            _productIdDropdown.gameObject.SetActive(false);
            UpdateInputFieldColor(_productIdInputField, false);
            return;
        }

        input = input.Trim().ToLower();
        UpdateInputFieldColor(_productIdInputField, ValidateProductId(input));
        if (string.IsNullOrEmpty(input))
        {
            _productIdDropdown.gameObject.SetActive(false);
            return;
        }

        var suggestions = _availableProductIds
            .Where(id => id != null && id.ToLower().Contains(input))
            .ToList();

        if (suggestions.Count == 0)
        {
            _productIdDropdown.gameObject.SetActive(false);
            return;
        }

        _productIdDropdown.ClearOptions();
        _productIdDropdown.AddOptions(suggestions);
        _productIdDropdown.gameObject.SetActive(true);
    }

    private async System.Threading.Tasks.Task UpdateProductIdAutoComplete()
    {
        try
        {
            var products = await _purchaseManager.GetProductsAsync();
            if (products == null || products.Count == 0)
            {
                _availableProductIds.Clear();
                return;
            }

            _availableProductIds = products
                .Where(p => p?.Id != null)
                .Select(p => p.Id)
                .ToList();
        }
        catch (Exception ex)
        {
            AppendStatusText($"Error updating auto-complete: {ex.Message}", "red");
        }
    }

    private void UpdateButtonInteractability(bool isActive)
    {
        bool wasActive = _initButton.interactable == !isActive; // Check if state changed
        if (wasActive == isActive) return; // Skip if no change

        _initButton.interactable = !isActive;
        _purchaseButton.interactable = isActive;
        _productIdInputField.interactable = isActive;
        _consumeButton.interactable = isActive;
        _purchaseTokenInputField.interactable = isActive;
        _showProductsButton.interactable = isActive;
        _showHistoryButton.interactable = true;
        _exportHistoryButton.interactable = _purchaseHistory.Count > 0;
        _retryButton.interactable = !string.IsNullOrEmpty(_lastFailedOperation);
        _checkStatusButton.interactable = isActive;
        _resetButton.interactable = true;
        _togglePanelsButton.interactable = true;
    }

    private void AppendStatusText(string status, string color = DefaultStatusColor)
    {
        if (_statusText == null)
        {
            Debug.LogError("StatusText is null, cannot append status.");
            return;
        }

        string newStatus = $"<color={color}>{DateTime.UtcNow:HH:mm:ss} UTC: {status}</color>";
        string[] currentLines = (_statusText.text ?? string.Empty).Split(new[] { "\n" }, StringSplitOptions.None);

        if (currentLines.Length >= MaxStatusLines)
        {
            var newLines = new List<string>(currentLines);
            newLines.RemoveAt(newLines.Count - 1);
            newLines.Insert(0, newStatus);
            _statusText.text = string.Join("\n", newLines);
        }
        else
        {
            _statusText.text = newStatus + (string.IsNullOrEmpty(_statusText.text) ? "" : "\n") + (_statusText.text ?? string.Empty);
        }

        if (_statusPanel != null)
        {
            _statusPanel.DOKill(); // Prevent animation overlap
            _statusPanel.alpha = 0f;
            _statusPanel.DOFade(1f, _textFadeDuration).SetEase(Ease.InOutQuad);
        }

        if (_statusScrollRect != null)
            _statusScrollRect.normalizedPosition = new Vector2(0, 1);
    }

    private void ToggleLoadingIndicator(bool isVisible)
    {
        if (_loadingIndicator != null)
            _loadingIndicator.SetActive(isVisible);
    }

    private bool ValidateProductId(string productId)
    {
        if (string.IsNullOrEmpty(productId))
        {
            AppendStatusText("Product ID cannot be empty.", "red");
            return false;
        }

        if (!System.Text.RegularExpressions.Regex.IsMatch(productId, ProductIdPattern))
        {
            AppendStatusText("Product ID contains invalid characters.", "red");
            return false;
        }

        return true;
    }

    private void LogPurchase(string purchaseToken)
    {
        if (string.IsNullOrEmpty(purchaseToken)) return;

        _purchaseHistory.Insert(0, purchaseToken);
        if (_purchaseHistory.Count > MaxPurchaseHistory)
            _purchaseHistory.RemoveAt(_purchaseHistory.Count - 1);

        AppendStatusText($"Purchase history updated. Recent token: {purchaseToken}", _successColor.ToHex());
        if (_historyScrollRect != null)
            _historyScrollRect.normalizedPosition = new Vector2(0, 1);
    }

    private void TogglePanel(CanvasGroup panel, bool isVisible, Vector2? startPosition = null)
    {
        if (panel == null) return;

        panel.DOKill(); // Prevent animation overlap
        panel.alpha = isVisible ? 1f : 0f;
        panel.interactable = isVisible;
        panel.blocksRaycasts = isVisible;

        if (isVisible && startPosition.HasValue)
        {
            var rectTransform = panel.GetComponent<RectTransform>();
            if (rectTransform != null)
            {
                rectTransform.anchoredPosition = startPosition.Value;
                rectTransform.DOAnchorPos(Vector2.zero, _panelSlideDuration).SetEase(Ease.OutQuad);
                rectTransform.DOFade(1f, _textFadeDuration).SetEase(Ease.InOutQuad);
            }
        }
    }

    private void TogglePanels(bool isVisible)
    {
        Vector2 startPosition = new Vector2(100f, 0); // Slide in from right
        TogglePanel(_statusPanel, isVisible, isVisible ? startPosition : null);
        TogglePanel(_productPanel, isVisible, isVisible ? startPosition : null);
        TogglePanel(_historyPanel, isVisible, isVisible ? startPosition : null);
    }

    private void ApplyPanelStyles()
    {
        foreach (var panel in new[] { _statusPanel, _productPanel, _historyPanel })
        {
            if (panel != null)
            {
                var image = panel.GetComponent<Image>();
                if (image != null)
                {
                    image.color = new Color(0.1f, 0.1f, 0.2f, 0.9f); // Slightly darker blue
                    // Note: Add a custom sprite with rounded corners or shader in Unity Inspector
                }
            }
        }

        foreach (var scrollRect in new[] { _statusScrollRect, _productScrollRect, _historyScrollRect })
        {
            if (scrollRect != null)
                scrollRect.scrollSensitivity = 1f;
        }

        if (_buttonGrid != null)
        {
            _buttonGrid.cellSize = new Vector2(120, 40);
            _buttonGrid.spacing = new Vector2(10, 10);
        }
    }

    private void UpdateInputFieldColor(TMP_InputField inputField, bool isValid)
    {
        if (inputField == null) return;
        var colors = inputField.colors;
        colors.normalColor = isValid ? _validInputColor : _invalidInputColor;
        colors.highlightedColor = isValid ? _validInputColor : _invalidInputColor;
        inputField.colors = colors;
    }

    private void SetupButtonHoverEffect(Button button, string tooltip)
    {
        if (button == null) return;
        var eventTrigger = button.gameObject.GetComponent<EventTrigger>() ?? button.gameObject.AddComponent<EventTrigger>();

        // Pointer Enter
        var entryEnter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        entryEnter.callback.AddListener((eventData) =>
        {
            _tooltipText.text = tooltip;
            button.transform.DOKill();
            button.transform.DOScale(_buttonHoverScale, _buttonScaleDuration).SetEase(Ease.OutQuad);
            var colors = button.colors;
            colors.normalColor = _hoverColor;
            button.colors = colors;
        });
        eventTrigger.triggers.Add(entryEnter);

        // Pointer Exit
        var entryExit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
        entryExit.callback.AddListener((eventData) =>
        {
            _tooltipText.text = string.Empty;
            button.transform.DOKill();
            button.transform.DOScale(Vector3.one, _buttonScaleDuration).SetEase(Ease.InQuad);
            var colors = button.colors;
            colors.normalColor = Color.white;
            button.colors = colors;
        });
        eventTrigger.triggers.Add(entryExit);

        // Pointer Click
        var entryClick = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
        entryClick.callback.AddListener((eventData) =>
        {
            button.transform.DOKill();
            button.transform.DOScale(0.95f, _buttonScaleDuration * 0.5f).SetEase(Ease.InQuad).OnComplete(() =>
                button.transform.DOScale(Vector3.one, _buttonScaleDuration * 0.5f).SetEase(Ease.OutQuad));
        });
        eventTrigger.triggers.Add(entryClick);
    }

    public IReadOnlyList<string> GetPurchaseHistory()
    {
        return _purchaseHistory.AsReadOnly();
    }

    private static string ToHex(this Color color)
    {
        return $"#{ColorUtility.ToHtmlStringRGB(color)}";
    }
} 
