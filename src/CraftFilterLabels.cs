using ValheimModCore;

namespace ValheimInventory
{
    internal static class CraftFilterLabels
    {
        private static string T(string en,string ru,string de)=>ModCore.Translate(en,ru,de);
        internal static string Group(CraftFilterGroup g)
        {
            switch(g)
            {
                case CraftFilterGroup.Tools:return T("Tools","Инструменты","Werkzeuge");
                case CraftFilterGroup.Materials:return T("Materials","Материалы","Materialien");
                case CraftFilterGroup.Weapons:return T("Weapons","Оружие","Waffen");
                case CraftFilterGroup.Armor:return T("Armor and accessories","Броня и аксессуары","Rüstung und Zubehör");
                case CraftFilterGroup.FoodHealth:return T("Health food","Еда на здоровье","Gesundheitsessen");
                case CraftFilterGroup.FoodStamina:return T("Stamina food","Еда на выносливость","Ausdaueressen");
                case CraftFilterGroup.FoodEitr:return T("Eitr food","Еда на эйтр","Eitr-Essen");
                case CraftFilterGroup.FoodBalanced:return T("Balanced food","Сбалансированная еда","Ausgewogenes Essen");
                case CraftFilterGroup.MeadHealth:return T("Health mead","Медовуха на здоровье","Gesundheitsmet");
                case CraftFilterGroup.MeadStamina:return T("Stamina mead","Медовуха на выносливость","Ausdauermet");
                case CraftFilterGroup.MeadEitr:return T("Eitr mead","Медовуха на эйтр","Eitr-Met");
                case CraftFilterGroup.MeadResistance:return T("Resistance mead","Медовуха сопротивления","Widerstandsmet");
                case CraftFilterGroup.MeadUtility:return T("Utility mead","Особая медовуха","Nutzmet");
                default:return T("Miscellaneous","Прочее","Sonstiges");
            }
        }
        internal static string Biome(CraftFilterBiome b)
        {
            switch(b)
            {
                case CraftFilterBiome.Meadows:return T("Meadows","Луга","Auenland");
                case CraftFilterBiome.BlackForest:return T("Black Forest","Чёрный лес","Dunkelwald");
                case CraftFilterBiome.Ocean:return T("Ocean","Океан","Ozean");
                case CraftFilterBiome.Swamp:return T("Swamp","Болота","Sumpf");
                case CraftFilterBiome.Mountains:return T("Mountains","Горы","Gebirge");
                case CraftFilterBiome.Plains:return T("Plains","Равнины","Ebenen");
                case CraftFilterBiome.Mistlands:return T("Mistlands","Туманные земли","Nebelgebiete");
                case CraftFilterBiome.Ashlands:return T("Ashlands","Пепельные земли","Aschlande");
                case CraftFilterBiome.DeepNorth:return T("Deep North","Северные земли","Tiefer Norden");
                default:return T("Unknown biome","Неизвестный биом","Unbekanntes Biom");
            }
        }
        internal static string Sub(string s)
        {
            switch(s)
            {
                case "Tools":return Group(CraftFilterGroup.Tools);
                case "Materials":return Group(CraftFilterGroup.Materials);
                case "Axes":return T("Axes","Топоры","Äxte");
                case "Swords":return T("Swords","Мечи","Schwerter");
                case "Knives":return T("Knives","Ножи","Messer");
                case "Clubs":return T("Clubs","Дубины","Keulen");
                case "Spears":return T("Spears","Копья","Speere");
                case "Polearms":return T("Polearms","Древковое оружие","Stangenwaffen");
                case "Bows":return T("Bows","Луки","Bögen");
                case "Crossbows":return T("Crossbows","Арбалеты","Armbrüste");
                case "Unarmed":return T("Unarmed","Кулачное оружие","Waffenlos");
                case "Elemental Magic":return T("Elemental magic","Магия стихий","Elementarmagie");
                case "Blood Magic":return T("Blood magic","Магия крови","Blutmagie");
                case "Shields":return T("Shields","Щиты","Schilde");
                case "Arrows":return T("Arrows","Стрелы","Pfeile");
                case "Bolts":return T("Bolts","Болты","Bolzen");
                case "Missiles":return T("Missiles","Снаряды","Geschosse");
                case "Bombs":return T("Bombs","Бомбы","Bomben");
                case "Throwing":return T("Throwing","Метательное","Wurfwaffen");
                case "Head":return T("Head","Головные уборы","Kopfbedeckung");
                case "Chest":return T("Chest","Нагрудники","Brust");
                case "Legs":return T("Legs","Поножи","Beine");
                case "Capes":return T("Capes","Плащи","Umhänge");
                case "Accessories":return T("Accessories","Аксессуары","Zubehör");
                case "Trinket":return T("Trinkets","Талисманы","Schmuck");
                case "Armor":return Group(CraftFilterGroup.Armor);
                case "Wood":return T("Wood","Древесина","Holz");
                case "Metals":return T("Metals","Металлы","Metalle");
                case "Gems":return T("Gems","Самоцветы","Edelsteine");
                case "Bait":return T("Bait","Наживка","Köder");
                case "Light":return T("Light sources","Источники света","Lichtquellen");
                case "Valuables":return T("Valuables","Ценности","Wertsachen");
                case "Seeds":return T("Seeds","Семена","Samen");
                case "Fish":return T("Fish","Рыба","Fisch");
                case "Trophies":return T("Trophies","Трофеи","Trophäen");
                case "Fireworks":return T("Fireworks","Фейерверки","Feuerwerk");
                case "Boss":return T("Boss offerings","Подношения боссам","Bossopfer");
                case "Mead":return T("Mead","Медовуха","Met");
                case "Food":return T("Food","Еда","Essen");
                case "Health":return T("Health","Здоровье","Gesundheit");
                case "Stamina":return T("Stamina","Выносливость","Ausdauer");
                case "Eitr":return T("Eitr","Эйтр","Eitr");
                case "Balanced":return T("Balanced","Сбалансированное","Ausgewogen");
                case "Feast":return T("Feasts","Пиры","Festmahle");
                case "Resistance":return T("Resistance","Сопротивление","Widerstand");
                case "Bog Witch":case "Utility":return T("Utility","Особое","Nutzen");
                case "Other":case "Misc Items":return Group(CraftFilterGroup.Misc);
                default:return s;
            }
        }
        internal static int Icon(CraftFilterGroup g)
        {
            switch(g)
            {
                case CraftFilterGroup.Tools:return 0;
                case CraftFilterGroup.Materials:return 1;
                case CraftFilterGroup.Weapons:return 2;
                case CraftFilterGroup.Armor:return 3;
                case CraftFilterGroup.FoodHealth:case CraftFilterGroup.MeadHealth:return 4;
                case CraftFilterGroup.FoodStamina:case CraftFilterGroup.MeadStamina:return 5;
                case CraftFilterGroup.FoodEitr:case CraftFilterGroup.MeadEitr:return 6;
                case CraftFilterGroup.FoodBalanced:return 7;
                case CraftFilterGroup.MeadResistance:return 9;
                case CraftFilterGroup.MeadUtility:return 10;
                default:return 8;
            }
        }
        internal static int Icon(CraftFilterBiome b)=>b==CraftFilterBiome.Unknown?20:11+(int)b;
    }
}
