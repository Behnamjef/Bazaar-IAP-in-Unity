using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Bazaar.Data;
using Bazaar.Poolakey;
using Bazaar.Poolakey.Data;
using UnityEngine;

public class PurchaseManager : MonoBehaviour
{
    [SerializeField] private string appKey = "";
    private Payment _payment;
    private bool _isInitialized;
    private readonly UnityMainThreadDispatcher _mainThreadDispatcher = new UnityMainThreadDispatcher();
    private const int MaxInitRetries = 3;
    private const int MaxPendingPurchasesToProcess = 10;

    private void Awake()
    {
        _mainThreadDispatcher.Init(this);
    }

    private void OnValidate()
    {
        if (string.IsNullOrEmpty(appKey))
        {
            Debug.LogWarning($"[{nameof(PurchaseManager)}] App key is not set in the Inspector.");
        }
    }

    public async Task<bool> Init(int retryCount = 0)
    {
        if (_isInitialized)
        {
            return true;
        }

        if (string.IsNullOrEmpty(appKey))
        {
            _mainThreadDispatcher.Enqueue(() => Debug.LogError("App key is not set."));
            return false;
        }

        try
        {
            var securityCheck = SecurityCheck.Enable(appKey);
            var paymentConfiguration = new PaymentConfiguration(securityCheck);
            _payment = new Payment(paymentConfiguration);

            var result = await _payment.Connect();
            _isInitialized = result.status == Status.Success;
            if (!_isInitialized)
            {
                if (retryCount < MaxInitRetries)
                {
                    _mainThreadDispatcher.Enqueue(() => Debug.LogWarning($"Initialization failed. Retrying {retryCount + 1}/{MaxInitRetries}..."));
                    await Task.Delay(1000); // Wait before retrying
                    return await Init(retryCount + 1);
                }
                _mainThreadDispatcher.Enqueue(() => Debug.LogError("Payment system initialization failed after maximum retries."));
            }
            return _isInitialized;
        }
        catch (Exception ex)
        {
            if (retryCount < MaxInitRetries)
            {
                _mainThreadDispatcher.Enqueue(() => Debug.LogWarning($"Initialization failed: {ex.Message}. Retrying {retryCount + 1}/{MaxInitRetries}..."));
                await Task.Delay(1000);
                return await Init(retryCount + 1);
            }
            _mainThreadDispatcher.Enqueue(() => Debug.LogError($"Initialization failed after maximum retries: {ex.Message}"));
            _isInitialized = false;
            return false;
        }
    }

    public async Task<Result<PurchaseInfo>> Purchase(string productId)
    {
        if (!_isInitialized)
        {
            return new Result<PurchaseInfo>(Status.Failure, null, "Payment system not initialized.");
        }

        if (string.IsNullOrEmpty(productId))
        {
            return new Result<PurchaseInfo>(Status.Failure, null, "Product ID is invalid.");
        }

        try
        {
            var result = await _payment.Purchase(productId);
            return result;
        }
        catch (Exception ex)
        {
            return new Result<PurchaseInfo>(Status.Failure, null, $"Purchase failed: {ex.Message}");
        }
    }

    public async Task<Result<bool>> Consume(string purchaseToken)
    {
        if (!_isInitialized)
        {
            return new Result<bool>(Status.Failure, false, "Payment system not initialized.");
        }

        if (string.IsNullOrEmpty(purchaseToken))
        {
            return new Result<bool>(Status.Failure, false, "Purchase token is invalid.");
        }

        try
        {
            var result = await _payment.Consume(purchaseToken);
            return result;
        }
        catch (Exception ex)
        {
            return new Result<bool>(Status.Failure, false, $"Consume failed: {ex.Message}");
        }
    }

    private void OnApplicationQuit()
    {
        if (_payment != null)
        {
            _payment.Disconnect();
        }
    }

    private void OnDestroy()
    {
        if (_payment != null)
        {
            // Clear event subscriptions to prevent memory leaks
            #pragma warning disable 0414
            _payment.OnPurchaseStateUpdate = null; // Note: Assumed; verify with Poolakey API
            #pragma warning restore 0414
            _payment.Disconnect();
        }
        _isInitialized = false;
        _mainThreadDispatcher.Unregister();
    }

    public async Task<Result<List<SKUDetails>>> QueryAvailableProducts(List<string> productIds)
    {
        if (!_isInitialized)
        {
            return new Result<List<SKUDetails>>(Status.Failure, null, "Payment system not initialized.");
        }

        if (productIds == null || productIds.Count == 0)
        {
            return new Result<List<SKUDetails>>(Status.Failure, null, "Product ID list is empty or null.");
        }

        try
        {
            var result = await _payment.GetSkuDetails(productIds);
            return result;
        }
        catch (Exception ex)
        {
            return new Result<List<SKUDetails>>(Status.Failure, null, $"Query available products failed: {ex.Message}");
        }
    }

    public async Task<Result<List<PurchaseInfo>>> GetPurchaseHistory()
    {
        if (!_isInitialized)
        {
            return new Result<List<PurchaseInfo>>(Status.Failure, null, "Payment system not initialized.");
        }

        try
        {
            var result = await _payment.QueryPurchases();
            return result;
        }
        catch (Exception ex)
        {
            return new Result<List<PurchaseInfo>>(Status.Failure, null, $"Get purchase history failed: {ex.Message}");
        }
    }

    public async Task<Result<bool>> CheckSubscriptionStatus(string productId)
    {
        if (!_isInitialized)
        {
            return new Result<bool>(Status.Failure, false, "Payment system not initialized.");
        }

        if (string.IsNullOrEmpty(productId))
        {
            return new Result<bool>(Status.Failure, false, "Product ID is invalid.");
        }

        try
        {
            var purchaseHistory = await _payment.QueryPurchases();
            if (purchaseHistory.status == Status.Success && purchaseHistory.data != null)
            {
                foreach (var purchase in purchaseHistory.data)
                {
                    if (purchase.ProductId == productId && purchase.PurchaseState == PurchaseState.Purchased)
                    {
                        // Note: Check for expiration or other states if Poolakey provides relevant data
                        // Example: if (purchase.ExpirationDate > DateTime.UtcNow) { return true; }
                        return new Result<bool>(Status.Success, true, "Subscription is active.");
                    }
                }
            }
            return new Result<bool>(Status.Success, false, "Subscription is inactive or not found.");
        }
        catch (Exception ex)
        {
            return new Result<bool>(Status.Failure, false, $"Check subscription status failed: {ex.Message}");
        }
    }

    public async Task<Result<List<PurchaseInfo>>> RestorePurchases()
    {
        if (!_isInitialized)
        {
            return new Result<List<PurchaseInfo>>(Status.Failure, null, "Payment system not initialized.");
        }

        try
        {
            var result = await _payment.QueryPurchases();
            if (result.status == Status.Success && result.data != null)
            {
                var validPurchases = result.data.FindAll(p => p.PurchaseState == PurchaseState.Purchased);
                return new Result<List<PurchaseInfo>>(Status.Success, validPurchases, "Purchases restored successfully.");
            }
            return result;
        }
        catch (Exception ex)
        {
            return new Result<List<PurchaseInfo>>(Status.Failure, null, $"Restore purchases failed: {ex.Message}");
        }
    }

    public async Task<Result<bool>> HandlePendingPurchases()
    {
        if (!_isInitialized)
        {
            return new Result<bool>(Status.Failure, false, "Payment system not initialized.");
        }

        try
        {
            var purchaseHistory = await _payment.QueryPurchases();
            if (purchaseHistory.status == Status.Success && purchaseHistory.data != null)
            {
                bool allSuccessful = true;
                int processedCount = 0;
                foreach (var purchase in purchaseHistory.data)
                {
                    if (purchase.PurchaseState == PurchaseState.Pending)
                    {
                        if (processedCount >= MaxPendingPurchasesToProcess)
                        {
                            _mainThreadDispatcher.Enqueue(() => Debug.LogWarning($"Stopped processing pending purchases; limit of {MaxPendingPurchasesToProcess} reached."));
                            break;
                        }
                        // Note: ConfirmPurchase is assumed; verify with Poolakey API
                        #pragma warning disable 0618
                        var result = await _payment.ConfirmPurchase(purchase.PurchaseToken);
                        #pragma warning restore 0618
                        if (result.status != Status.Success)
                        {
                            allSuccessful = false;
                            _mainThreadDispatcher.Enqueue(() => Debug.LogWarning($"Failed to handle pending purchase for token: {purchase.PurchaseToken}"));
                        }
                        processedCount++;
                    }
                }
                return new Result<bool>(Status.Success, allSuccessful, allSuccessful ? "All pending purchases handled successfully." : "Some pending purchases failed.");
            }
            return new Result<bool>(Status.Success, true, "No pending purchases found.");
        }
        catch (Exception ex)
        {
            return new Result<bool>(Status.Failure, false, $"Handle pending purchases failed: {ex.Message}");
        }
    }

    public async Task<Result<bool>> ValidatePurchase(PurchaseInfo purchaseInfo)
    {
        if (!_isInitialized)
        {
            return new Result<bool>(Status.Failure, false, "Payment system not initialized.");
        }

        if (purchaseInfo == null || string.IsNullOrEmpty(purchaseInfo.PurchaseToken))
        {
            return new Result<bool>(Status.Failure, false, "Invalid purchase information.");
        }

        try
        {
            // Note: VerifyPurchase is assumed; verify with Poolakey API
            #pragma warning disable 0618
            var result = await _payment.VerifyPurchase(purchaseInfo.PurchaseToken, purchaseInfo.ProductId);
            #pragma warning restore 0618
            return result.status == Status.Success
                ? new Result<bool>(Status.Success, true, "Purchase validated successfully.")
                : new Result<bool>(Status.Failure, false, "Purchase validation failed.");
        }
        catch (Exception ex)
        {
            return new Result<bool>(Status.Failure, false, $"Validate purchase failed: {ex.Message}");
        }
    }

    public void SubscribeToPurchaseUpdates(Action<PurchaseInfo, PurchaseState> onPurchaseUpdate)
    {
        if (!_isInitialized)
        {
            _mainThreadDispatcher.Enqueue(() => Debug.LogError("Payment system not initialized."));
            return;
        }

        if (onPurchaseUpdate == null)
        {
            _mainThreadDispatcher.Enqueue(() => Debug.LogError("Purchase update callback is null."));
            return;
        }

        try
        {
            // Note: OnPurchaseStateUpdate is assumed; verify with Poolakey API
            #pragma warning disable 0414
            _payment.OnPurchaseStateUpdate += (purchaseInfo, state) =>
            {
                _mainThreadDispatcher.Enqueue(() => onPurchaseUpdate?.Invoke(purchaseInfo, state));
            };
            #pragma warning restore 0414
        }
        catch (Exception ex)
        {
            _mainThreadDispatcher.Enqueue(() => Debug.LogError($"Failed to subscribe to purchase updates: {ex.Message}"));
        }
    }

    public void UnsubscribeFromPurchaseUpdates()
    {
        if (_payment != null)
        {
            // Note: OnPurchaseStateUpdate is assumed; verify with Poolakey API
            #pragma warning disable 0414
            _payment.OnPurchaseStateUpdate = null;
            #pragma warning restore 0414
        }
    }

    public async Task<Result<string>> GetProductPrice(string productId)
    {
        if (!_isInitialized)
        {
            return new Result<string>(Status.Failure, null, "Payment system not initialized.");
        }

        if (string.IsNullOrEmpty(productId))
        {
            return new Result<string>(Status.Failure, null, "Product ID is invalid.");
        }

        try
        {
            var result = await _payment.GetSkuDetails(new List<string> { productId });
            if (result.status == Status.Success && result.data != null && result.data.Count > 0)
            {
                var skuDetails = result.data[0];
                return new Result<string>(Status.Success, skuDetails.Price, "Product price retrieved successfully.");
            }
            return new Result<string>(Status.Failure, null, "Failed to retrieve product price.");
        }
        catch (Exception ex)
        {
            return new Result<string>(Status.Failure, null, $"Get product price failed: {ex.Message}");
        }
    }

    public async Task<Result<PurchaseInfo>> UpgradeOrDowngradeSubscription(string oldProductId, string newProductId)
    {
        if (!_isInitialized)
        {
            return new Result<PurchaseInfo>(Status.Failure, null, "Payment system not initialized.");
        }

        if (string.IsNullOrEmpty(oldProductId) || string.IsNullOrEmpty(newProductId))
        {
            return new Result<PurchaseInfo>(Status.Failure, null, "Invalid product ID(s).");
        }

        try
        {
            var purchaseHistory = await _payment.QueryPurchases();
            if (purchaseHistory.status == Status.Success && purchaseHistory.data != null)
            {
                var oldPurchase = purchaseHistory.data.Find(p => p.ProductId == oldProductId && p.PurchaseState == PurchaseState.Purchased);
                if (oldPurchase != null)
                {
                    // Note: Purchase with old token for upgrade/downgrade is assumed; verify with Poolakey API
                    #pragma warning disable 0618
                    var result = await _payment.Purchase(newProductId, oldPurchase.PurchaseToken);
                    #pragma warning restore 0618
                    return result;
                }
            }
            return new Result<PurchaseInfo>(Status.Failure, null, "Current subscription not found or inactive.");
        }
        catch (Exception ex)
        {
            return new Result<PurchaseInfo>(Status.Failure, null, $"Subscription upgrade/downgrade failed: {ex.Message}");
        }
    }

    public async Task<Result<bool>> AcknowledgePurchase(string purchaseToken)
    {
        if (!_isInitialized)
        {
            return new Result<bool>(Status.Failure, false, "Payment system not initialized.");
        }

        if (string.IsNullOrEmpty(purchaseToken))
        {
            return new Result<bool>(Status.Failure, false, "Invalid purchase token.");
        }

        try
        {
            // Note: AcknowledgePurchase is assumed; verify with Poolakey API
            #pragma warning disable 0618
            var result = await _payment.AcknowledgePurchase(purchaseToken);
            #pragma warning restore 0618
            return result.status == Status.Success
                ? new Result<bool>(Status.Success, true, "Purchase acknowledged successfully.")
                : new Result<bool>(Status.Failure, false, "Failed to acknowledge purchase.");
        }
        catch (Exception ex)
        {
            return new Result<bool>(Status.Failure, false, $"Acknowledge purchase failed: {ex.Message}");
        }
    }
}

public class UnityMainThreadDispatcher
{
    private readonly Queue<Action> _executionQueue = new Queue<Action>();
    private UnityMainThreadDispatcherUpdater _updater;

    public void Init(MonoBehaviour owner)
    {
        _updater = UnityMainThreadDispatcherUpdater.Instance;
        if (_updater != null)
        {
            _updater.Register(this);
        }
        else
        {
            Debug.LogError("UnityMainThreadDispatcherUpdater instance is null.");
        }
    }

    public void Unregister()
    {
        if (_updater != null)
        {
            _updater.Unregister(this);
        }
    }

    public void Enqueue(Action action)
    {
        if (action == null) return;
        lock (_executionQueue)
        {
            _executionQueue.Enqueue(action);
        }
    }

    public void Update()
    {
        lock (_executionQueue)
        {
            while (_executionQueue.Count > 0)
            {
                _executionQueue.Dequeue().Invoke();
            }
        }
    }
}

public class UnityMainThreadDispatcherUpdater : MonoBehaviour
{
    private static UnityMainThreadDispatcherUpdater _instance;
    private readonly List<UnityMainThreadDispatcher> _dispatchers = new List<UnityMainThreadDispatcher>();

    public static UnityMainThreadDispatcherUpdater Instance
    {
        get
        {
            if (_instance == null)
            {
                var go = new GameObject("UnityMainThreadDispatcherUpdater");
                _instance = go.AddComponent<UnityMainThreadDispatcherUpdater>();
                DontDestroyOnLoad(go);
            }
            return _instance;
        }
    }

    public void Register(UnityMainThreadDispatcher dispatcher)
    {
        if (dispatcher != null && !_dispatchers.Contains(dispatcher))
        {
            _dispatchers.Add(dispatcher);
        }
    }

    public void Unregister(UnityMainThreadDispatcher dispatcher)
    {
        if (dispatcher != null)
        {
            _dispatchers.Remove(dispatcher);
        }
    }

    private void Update()
    {
        // Create a copy to avoid modification during iteration
        var dispatchers = new List<UnityMainThreadDispatcher>(_dispatchers);
        foreach (var dispatcher in dispatchers)
        {
            dispatcher.Update();
        }
    }

    private void OnDestroy()
    {
        _dispatchers.Clear();
        if (_instance == this)
        {
            _instance = null;
        }
    }
} 
