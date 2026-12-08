using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "GO HOME/Shop catalog", fileName = "ShopCatalog")]
public sealed class GoHomeShopCatalog : ScriptableObject
{
    [Serializable]
    public sealed class GoldPack
    {
        [Min(1)] public int amount = 1000;
        public string price = "49.000 đ";
        [Range(0, 5)] public int artworkIndex;
        public Texture2D customArtwork;
    }

    public List<GoldPack> goldPacks = new List<GoldPack>();

    public void SetDefaults()
    {
        goldPacks.Clear();
        for (int i = 0; i < GoHomeShopController.PackAmounts.Length; i++)
            goldPacks.Add(new GoldPack {
                amount = GoHomeShopController.PackAmounts[i],
                price = GoHomeShopController.PackPrices[i].Replace(" d", " đ"),
                artworkIndex = i
            });
    }
}
