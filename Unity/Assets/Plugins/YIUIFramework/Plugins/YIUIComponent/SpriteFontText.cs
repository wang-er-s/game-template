using System.Text;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;

namespace YIUIFramework
{
    [RequireComponent(typeof(CustomTextMeshProUGUI))]
    public class SpriteFontText : MonoBehaviour
    {
        private CustomTextMeshProUGUI tmp;
        public TMP_SpriteAsset SpriteAsset;
        private int spriteMaxIndex;
        private static StringBuilder stringBuilder = new StringBuilder();

        private void Awake()
        {
            tmp = GetComponent<CustomTextMeshProUGUI>();
            this.tmp.spriteAsset = this.SpriteAsset;
            spriteMaxIndex = this.SpriteAsset.spriteCharacterTable.Count - 1;
        }

        public void SetText(string text)
        { 
            stringBuilder.Clear();
            foreach (var c in text)
            {
                var index = GetCharIndex(c);
                if (index < 0 || index > this.spriteMaxIndex)
                {
                    stringBuilder.Append(c);
                }
                else
                {
                    stringBuilder.Append($"<sprite={index}>");
                }
            }
            this.tmp.text = stringBuilder.ToString();
        }
        
        const short zeroUnicode = 48;
        private short GetCharIndex(char c)
        {
            return (short)((short)c - zeroUnicode);
        }
    }
}