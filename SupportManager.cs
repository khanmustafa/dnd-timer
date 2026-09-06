using Android.App;
using Android.BillingClient.Api;

namespace DndTimer;

/// <summary>Handles the optional, non-consumable Google Play support purchase.</summary>
public sealed class SupportManager : IDisposable
{
    public const string ProductId = "support_quietmode";

    readonly Activity _activity;
    readonly BillingClient _client;
    readonly Action<string, bool> _stateChanged;
    ProductDetails? _details;
    bool _disposed;

    public SupportManager(Activity activity, Action<string, bool> stateChanged)
    {
        _activity = activity;
        _stateChanged = stateChanged;
        var pending = PendingPurchasesParams.NewBuilder().EnableOneTimeProducts().Build();
        var builder = BillingClient.NewBuilder(activity);
        builder.SetListener(OnPurchasesUpdated);
        builder.EnablePendingPurchases(pending);
        builder.EnableAutoServiceReconnection();
        _client = builder.Build();
    }

    public async Task InitializeAsync()
    {
        SetState("Checking Google Play price…", false);
        try
        {
            var connection = await _client.StartConnectionAsync();
            if (connection.ResponseCode != BillingResponseCode.Ok)
            {
                SetState("Support is available when installed from Google Play", false);
                return;
            }

            var purchases = await _client.QueryPurchasesAsync(QueryPurchasesParams.NewBuilder()
                .SetProductType(BillingClient.ProductType.Inapp).Build());
            var owned = purchases.Purchases?.FirstOrDefault(IsOurCompletedPurchase);
            if (owned is not null)
            {
                await CompletePurchaseAsync(owned);
                return;
            }

            var product = QueryProductDetailsParams.Product.NewBuilder()
                .SetProductId(ProductId).SetProductType(BillingClient.ProductType.Inapp).Build();
            var query = QueryProductDetailsParams.NewBuilder()
                .SetProductList(new List<QueryProductDetailsParams.Product> { product }).Build();
            var result = await _client.QueryProductDetailsAsync(query);
            _details = result.ProductDetailsList?.FirstOrDefault(x => x.ProductId == ProductId);
            var offer = _details?.GetOneTimePurchaseOfferDetails();
            SetState(offer is null ? "Support is available when installed from Google Play" : $"Support for {offer.FormattedPrice}", offer is not null);
        }
        catch
        {
            SetState("Support is available when installed from Google Play", false);
        }
    }

    public void LaunchPurchase()
    {
        if (_details is null) return;
        var offer = _details.GetOneTimePurchaseOfferDetails();
        if (offer is null) return;

        var itemBuilder = BillingFlowParams.ProductDetailsParams.NewBuilder().SetProductDetails(_details);
        if (!string.IsNullOrWhiteSpace(offer.OfferToken)) itemBuilder.SetOfferToken(offer.OfferToken);
        var flow = BillingFlowParams.NewBuilder()
            .SetProductDetailsParamsList(new List<BillingFlowParams.ProductDetailsParams> { itemBuilder.Build() })
            .Build();
        var result = _client.LaunchBillingFlow(_activity, flow);
        if (result.ResponseCode != BillingResponseCode.Ok && result.ResponseCode != BillingResponseCode.UserCancelled)
            SetState("Google Play couldn't start the purchase. Please try again.", true);
    }

    void OnPurchasesUpdated(BillingResult result, IList<Purchase> purchases)
    {
        if (result.ResponseCode == BillingResponseCode.UserCancelled) return;
        if (result.ResponseCode != BillingResponseCode.Ok)
        {
            SetState("Purchase wasn't completed. You can try again.", _details is not null);
            return;
        }
        var purchase = purchases?.FirstOrDefault(IsOurCompletedPurchase);
        if (purchase is not null) _ = CompletePurchaseAsync(purchase);
    }

    static bool IsOurCompletedPurchase(Purchase purchase) =>
        purchase.PurchaseState == PurchaseState.Purchased && purchase.Products.Contains(ProductId);

    async Task CompletePurchaseAsync(Purchase purchase)
    {
        try
        {
            if (!purchase.IsAcknowledged)
            {
                var acknowledgement = await _client.AcknowledgePurchaseAsync(AcknowledgePurchaseParams.NewBuilder()
                    .SetPurchaseToken(purchase.PurchaseToken).Build());
                if (acknowledgement.ResponseCode != BillingResponseCode.Ok) return;
            }
            SetState("Thank you for supporting QuietMode ♥", false);
        }
        catch { SetState("Purchase received. Google Play is confirming it.", false); }
    }

    void SetState(string message, bool enabled)
    {
        if (_disposed || _activity.IsFinishing) return;
        _activity.RunOnUiThread(() => { if (!_disposed) _stateChanged(message, enabled); });
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _client.EndConnection();
        _client.Dispose();
    }
}
