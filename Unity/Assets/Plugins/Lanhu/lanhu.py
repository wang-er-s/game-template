import re
import DrissionPage as dp
from DrissionPage._pages.mix_tab import MixTab
from DrissionPage._elements.none_element import NoneElement
from DrissionPage._elements.chromium_element import ChromiumElement
import os
import json
root_dir = os.path.dirname(os.path.abspath(__file__))


class LayerType:
    Empty = "Empty"
    Image = "Image"
    Text = "Text"


class Item:
    def __init__(self, name, pos, size, transparent):
        self.name = name
        self.pos = pos
        self.size = size
        self.transparent = transparent
        self.type = LayerType.Image if isinstance(self, ImageItem) else LayerType.Text


class ImageItem(Item):
    image_name = ""

class TextItem(Item):
    text = ""
    color = ""
    color_alpha = ""
    font_size = ""
    font_family = ""
    outline_color = ""
    outline_alpha = ""
    outline_width = ""

def layer_type(tab: MixTab):
    ele = tab.ele("@@class=item_title@@text()=不透明度", timeout=0)
    if (not ele):
        return LayerType.Empty
    ele = tab.eles(".annotation_item", timeout=0).filter_one().text("文本")
    if (ele):
        return LayerType.Text
    else:
        return LayerType.Image


def get_trans(tab: MixTab):
    ele = tab.ele("@@class=item_title@@text()=位置").parent()
    pos = {}
    pos["x"] = int(ele.child(index=2).text.replace("px", ""))
    pos["y"] = int(ele.child(index=3).text.replace("px", ""))
    ele = tab.ele("@@class=item_title@@text()=大小").parent()
    size = {}
    size["x"] = int(ele.child(index=2).text.replace("px", ""))
    size["y"] = int(ele.child(index=3).text.replace("px", ""))
    has_transparent = not isinstance(
        tab.eles("class=item_title", timeout=0).filter_one().text("不透明度"), NoneElement)

    transparent = 100
    if has_transparent:
        transparent = tab.ele(
            "@@class=item_title@@text()=不透明度").parent().child(index=2).text.replace("%", "")
    return pos, size, transparent


def get_text(tab: MixTab, item: TextItem):
    text_ele = tab.ele("@@class=subtitle@@text()=文本").parent()
    if(not text_ele.ele(".layer_color", timeout=0)):
        print(f"文本{item.name} 不支持")
        item.text = "不支持的蓝湖组件"
        return
    item.text = text_ele.ele(
        "@@class=item_title@@text()=内容").parent().child(index=2).text.replace("px", "")
    item.font_family = text_ele.ele(
        "@@class=item_title@@text()=字体").parent().child(index=2).text
    item.font_size = float(text_ele.ele(
        "@@class=item_title@@text()=字号").parent().child(index=2).text.replace("px", ""))
    item.color_alpha = int(text_ele.ele(".layer_color").eles(
        "t:span").filter_one().text("%").text.replace("%", ""))
    item.color = text_ele.ele(".layer_color").eles("t:span").filter_one().text("#").text
    outline_ele = tab.ele("@@class=subtitle@@text()=外边框", timeout=0)
    if (not outline_ele):
        return
    outline_ele = outline_ele.parent()
    item.outline_width = int(outline_ele.ele(
        "@@class=item_title@@text()=粗细").parent().child(index=2).text.replace("px", ""))
    item.outline_color = outline_ele.ele(".layer_color").eles(
        "t:span").filter_one().text("#").text
    item.outline_alpha = int(outline_ele.ele(".layer_color").eles(
        "t:span").filter_one().text("%").text.replace("%", ""))

def remove_duplicates(items:list[dict]):
    seen = {}  # 用元组 (pos, size, name) 作为 key
    result = []
    for item in items:
        key = (json.dumps(item["pos"]), json.dumps(item["size"]), item["name"])  # 假设 item 是字典
        if key not in seen:
            seen[key] = True  # 标记已存在
            result.append(item)
    return result

def parse_one(ui_name: str, groups: dict[str, list[dict[str, ChromiumElement]]], tab: MixTab):
    if(os.path.exists(f"{ui_name}.json")):
        return
    has_found = False
    ui_names = []
    for group_name in groups.keys():
        for child in groups[group_name]:
            ui_names.append(child["name"])
            if (child["name"] == ui_name):
                try:    
                    child["ele"].click()
                    has_found = True
                    break
                except Exception as e:
                    print(f"点击{child['name']}失败，错误：{e}")
                    return

    if (not has_found):
        print(f"未找到{ui_name}，可选的有：{ui_names}")
        return
    tab.wait(2)
    page_root = tab.ele(".layer_interactive")
    items = []
    for ele in page_root.eles(".^layers_item"):
        for i in range(5):
            ele.click()
            layer_name = tab.ele(".layer_name layer_name_wrap").text
            ele_type = layer_type(tab)
            if(layer_name.startswith("#")): continue
            if("图层" in layer_name): continue
            layer_name = re.sub(r"\s*拷贝\s*\d*", "", layer_name)
            pos, size, transparent = get_trans(tab)
            if (ele_type == LayerType.Image):
                item = ImageItem(layer_name, pos, size, transparent)
                item.image_name = layer_name
                items.append(item.__dict__)
            elif (ele_type == LayerType.Text):
                item = TextItem(layer_name, pos, size, transparent)
                get_text(tab, item)
                items.append(item.__dict__)

    # 剔除items中pos和size相同的元素
    items = remove_duplicates(items)
    with open(f"{ui_name}.json", "w", encoding="utf-8") as f:
        json.dump(items, f, ensure_ascii=False, indent=4)


def parse_group(group_name: str,  tab: MixTab):
    groups = get_all_groups(tab)
    group = groups[group_name]
    for child in group:
        groups = get_all_groups(tab)
        parse_one(child["name"], groups, tab)

def get_all_groups(tab: MixTab) -> dict[str, list[dict[str, ChromiumElement]]]:
    page_root = tab.ele(".vertical lan-dnd-list lan-tree-list deep-0")
    items = {}
    for ele in page_root.eles(".item folder-icon", timeout=0):
        ele.click()

    for ele in page_root.eles(".item folder-icon expand", timeout=0):
        group = ele.parent(".lan-tree-list-item")
        children = []
        for child_ele in group.eles(".lan-tree-list-item"):
            children.append({"name": child_ele.text, "ele": child_ele})
        items[ele.text] = children
    return items

def move_common_pic(png_dir: str, ignore_dir: list[str]):
    """
    将通用的图片的图片移动到common目录下
    """
    imgs = {}
    for root, dirs, files in os.walk(png_dir):
        for file in files:
            if(file.endswith(".png")):
                imgs[file.replace(".png", "")] = os.path.join(root, file)
            if(file.endswith(".jpg")):
                imgs[file.replace(".jpg", "")] = os.path.join(root, file)
            
    keys = list(imgs.keys())
    for key in keys:
        for dir in ignore_dir:
            if(dir in imgs[key]):
                del imgs[key]

    img_count = {}
    for file in os.listdir(root_dir):
        if(file.endswith(".json")):
            with open(file, "r", encoding="utf-8") as f:
                data = json.load(f)
                for item in data:
                    if(item["type"] == "Image"):
                        if(item["image_name"] not in imgs):
                            data.remove(item)
                        else:
                            if(item["image_name"] not in img_count):
                                img_count[item["image_name"]] = [file]
                            else:
                                if(file not in img_count[item["image_name"]]):
                                    img_count[item["image_name"]].append(file)
    
    for img in img_count:
        if(len(img_count[img]) > 1):
            # move to common
            img_name = os.path.basename(imgs[img])
            target_file = os.path.join(png_dir, img_name)
            if(not os.path.exists(target_file)):
                os.rename(imgs[img], target_file)
                print(f"移动{img}，存在{(img_count[img])}")


def create_broswer():
    options = dp.ChromiumOptions()
    options.set_retry(3, 1)
    options.set_local_port(9333)
    options.set_user_data_path(root_dir + "/user_data")
    browser = dp.ChromiumPage(options)
    return browser


# 第一次需要登录一下蓝湖，只调用create_broswer()
# 登陆完不要关闭界面，跳转到需要解析的group或者单个界面
# 然后调用parse_one()或者parse_group()
if __name__ == "__main__":
    page = create_broswer()
    tab = page.get_tab(title="蓝湖")
    # parse_group("大西瓜", tab)
    groups = get_all_groups(tab)
    parse_one("20西瓜-商店", groups, tab)
    # move_common_pic(r"E:\xiuxian333\FruitMerge\UI", [])
