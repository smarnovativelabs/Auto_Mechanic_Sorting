using System.Linq;
using UnityEngine;
using UnityEngine.UI;

public class InAppBtn : MonoBehaviour
{
    public Text headingTxt, rewardDesc, priceTxt;
    public Image displayImg;
    public Transform valueTagCntnr;
    public InAppProduct productToBuy;
    float refreshAt;
    public virtual void OnInitializeIAPBtn(InAppProduct product)
    {
        productToBuy = product;
        if (headingTxt) headingTxt.text = product.productName;
        if (rewardDesc) rewardDesc.text = string.Join(" + ", product.rewards.Select(r => r.rewardType == RewardType.RemoveAds ? r.rewardDesc : r.amount + " " + r.rewardDesc));
        if (displayImg && product.icon) displayImg.sprite = product.icon;
        RefreshPrice();
    }
    public void Purchase()
    {
        var store = StoreManager.Instance;
        if (store && productToBuy != null) store.OnRequestPurchase(store.FindProduct(productToBuy.productID));
    }
    void OnEnable() { StoreManager.PurchaseSucceeded += Purchased; }
    void OnDisable() { StoreManager.PurchaseSucceeded -= Purchased; }
    void Purchased(InAppProduct product) { if (productToBuy != null && product.productID == productToBuy.productID) OnSuccessPurchase(); }
    void Update() { if (Time.unscaledTime >= refreshAt) { refreshAt = Time.unscaledTime + .5f; RefreshPrice(); } }
    void RefreshPrice()
    {
        if (productToBuy == null) return;
        var store = StoreManager.Instance;
        bool owned = productToBuy.productID == StoreManager.SortingRemoveAds && PlayerPrefs.GetInt("RemoveAds", 0) == 1;
        string price = store ? store.StorePrice(productToBuy.productID) : null;
        if (priceTxt) priceTxt.text = owned ? "ADS REMOVED" : price ?? "Unavailable";
        var button = GetComponent<Button>();
        if (button) button.interactable = store && !store.PurchaseBusy && !owned && price != null;
    }
    public virtual void OnSuccessPurchase() { RefreshPrice(); }
}