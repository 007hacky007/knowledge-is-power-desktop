// The port's own code: only the data a SpawnPaint action holds about the thrown paint.
using UnityEngine;

public class NewInst_Ball4
{
    [System.Serializable]
    public class Decal
    {
        public Texture2D DecalColour;
        public Texture2D DecalNormal;
    }

    [System.Serializable]
    public class Bullet
    {
        public string input;
        public GameObject bullet;
        public Color[] TintColors;
        public Decal[] Decals;
        public Vector2 sizeMinMax;
        public string targetColourProperty;
        public string targetNormalProperty;
        public float normalBlendBias;
        public float normalBlendScale;
        public NewWish_Ball3.NewSplatType splatType;
    }
}
