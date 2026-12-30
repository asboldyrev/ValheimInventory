using System;
using System.IO;
using UnityEngine;

namespace ValheimInventory
{
    internal sealed class CraftFilterIcons : IDisposable
    {
        private const int Size=48,Count=22;
        private readonly Sprite[] sprites=new Sprite[Count];
        private readonly Texture2D[] textures=new Texture2D[Count];
        private byte[] data;
        internal Sprite Get(int index)
        {
            if(index<0 || index>=Count)throw new ArgumentOutOfRangeException(nameof(index));
            if(sprites[index]!=null)return sprites[index];
            if(data==null)
            {
                using(var stream=typeof(CraftFilterIcons).Assembly.GetManifestResourceStream("ValheimInventory.FilterIcons"))
                {
                    if(stream==null)throw new InvalidOperationException("Filter icons missing");
                    using(var reader=new StreamReader(stream))data=Convert.FromBase64String(reader.ReadToEnd());
                }
                if(data.Length!=Size*Size*Count)throw new InvalidOperationException("Invalid filter icon resource");
            }
            var pixels=new Color32[Size*Size];
            for(int i=0;i<pixels.Length;i++)pixels[i]=new Color32(255,255,255,data[index*pixels.Length+i]);
            var texture=new Texture2D(Size,Size,TextureFormat.RGBA32,false);
            try
            {
                texture.name="Lucide craft filter "+index;
                texture.filterMode=FilterMode.Bilinear;texture.wrapMode=TextureWrapMode.Clamp;
                texture.SetPixels32(pixels);texture.Apply(false,false);
                var sprite=Sprite.Create(texture,new Rect(0,0,Size,Size),new Vector2(.5f,.5f),100f,0,SpriteMeshType.FullRect);
                textures[index]=texture;sprites[index]=sprite;return sprite;
            }
            catch{UnityEngine.Object.Destroy(texture);throw;}
        }
        public void Dispose()
        {
            foreach(var sprite in sprites)if(sprite!=null)UnityEngine.Object.Destroy(sprite);
            foreach(var texture in textures)if(texture!=null)UnityEngine.Object.Destroy(texture);
        }
    }
}
