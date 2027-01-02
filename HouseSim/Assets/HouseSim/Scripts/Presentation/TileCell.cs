using UnityEngine;

namespace HouseSim.Presentation
{
    public sealed class TileCell : MonoBehaviour
    {
        [SerializeField] private int column;
        [SerializeField] private int row;

        public int Column => column;
        public int Row => row;
        public string Label => $"西墙 · {(row == 0 ? "下排" : "上排")}{(column == 0 ? "左" : column == 1 ? "中" : "右")}格";

        public void Initialize(int columnIndex, int rowIndex)
        {
            column = columnIndex;
            row = rowIndex;
        }
    }
}
