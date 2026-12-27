// Reference WotRServiceBar.dll in your mod and call Workshop.Register() once at Load.
// This sample is not part of the distributed runtime.
using System;
using System.Linq;
using TMPro;
using UnityEngine;
using WotRServiceBar;
using static WotRServiceBar.NativeUI;

namespace Example
{
    public static class Workshop
    {
        public static void Register()
        {
            ServiceBar.Register("example.workshop", () => "工坊", Build);
        }

        private static void Build(Page page)
        {
            var ui=page.UI;
            var panels=ui.Columns(page.Root);
            var title=ui.Text(panels[0],"");
            Place(title.rectTransform,0,.87f,1,1);
            page.Refresh=()=>title.text=page.Unit?.CharacterName ?? "未选择角色";

            var detail=ui.Text(panels[2],"请选择一件物品");
            Place(detail.rectTransform,0,.5f,1,.9f);
            var list=ui.List(panels[1]);
            Place((RectTransform)list.transform,0,0,1,.86f);
            var names=new[]{"长剑","战斧","皮甲","重盾"};
            var rows=names.Select(name=>
            {
                var row=Row(list,48);
                ui.ActionButton(row,name,()=>detail.text=name);
                return row;
            }).ToArray();
            string filter="";
            int category=0;
            void Apply()
            {
                for(int i=0;i<names.Length;++i)
                    rows[i].gameObject.SetActive(i/2==category && names[i].Contains(filter));
            }
            Place(ui.Tabs(panels[0],new[]{"武器","防具"},0,i=>{category=i; Apply();}),0,.72f,1,.80f);
            var search=ui.Search(panels[1],"搜索物品",s=>{filter=s; Apply();});
            Place((RectTransform)search.transform,0,.90f,1,.98f);
            Apply();

            int count=1;
            Place(ui.Stepper(panels[2],count,1,5,n=>count=n),0,.35f,1,.43f);
            var action=ui.ActionButton(panels[2],"预览",()=>
                ui.Confirm(page.Root,"预览 "+count+" 件物品？","确定","取消",()=>detail.text="预览完成"));
            Place((RectTransform)action.transform,0,.20f,1,.29f);
        }
    }
}
