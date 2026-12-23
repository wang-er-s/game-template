using System;

namespace ET
{
    [Serializable]
    public class CloneChecker
    {
        public string GUID;
        
        public bool IsEmpty()
        {
            return string.IsNullOrEmpty(GUID);
        }

        public bool IsClone(string guid)
        {
            return guid != GUID;
        }

        public CloneChecker(string guid)
        {
            this.GUID = guid;
        }
    }
}