using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;

namespace TaleWorlds.CampaignSystem.Party
{
    public struct Row
    {
        public CharacterObject Character;
        public int Number, WoundedNumber;
    }

    public sealed class TroopRoster
    {
        public readonly List<Row> Rows = new List<Row>();
        public int Count => Rows.Count;
        public void Add(CharacterObject troop,int n = 1,int wounded = 0) =>
            Rows.Add(new Row { Character=troop, Number=n, WoundedNumber=wounded });
        public bool Contains(CharacterObject obj) => Rows.Exists(r=>r.Character==obj);
        public CharacterObject this[int index] => Rows[index].Character;
        public Row GetElementCopyAtIndex(int i) => Rows[i];
        public void Clear() => Rows.Clear();
    }
}

namespace TaleWorlds.Core
{
    public class InquiryElement
    {
        public readonly object Identifier;
        public readonly string Title;
        public InquiryElement(object id,string text,object image,bool enabled,string hint)
        { Identifier=id; Title=text; }
    }

    public class MultiSelectionInquiryData
    {
        public List<InquiryElement> Options;
        public Action<List<InquiryElement>> Yes, No;
        public MultiSelectionInquiryData(string title,string description,List<InquiryElement> items,
            bool exit,int min,int max,string accept,string cancel,Action<List<InquiryElement>> yes,
            Action<List<InquiryElement>> no)
        { Options=items; Yes=yes; No=no; }
    }

    public static class MBInformationManager
    {
        public static MultiSelectionInquiryData Active;
        public static void ShowMultiSelectionInquiry(MultiSelectionInquiryData box,bool pause)
        {
            if (Active!=null || !pause) throw new InvalidOperationException("overlapping menu");
            Active=box;
        }
        public static void Choose(string name)
        {
            var box = Active ?? throw new Exception("inquiry not open");
            var item = box.Options.Find(x=>x.Identifier.ToString()==name);
            Active = null;
            if (name==null) box.No(null);
            else if (item!=null) box.Yes(new List<InquiryElement> { item });
            else throw new Exception("bad item " + name);
        }
    }
}
