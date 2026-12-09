namespace Application.Translation
{
    /// <summary>
    /// Room names are short and have no context, and the offline model handles them badly: most of them, from
    /// "Twin Room" to "Presidential Suite", came back as "Полулюкс". So they are not sent to the translator.
    /// Common names are translated from this list; the rest are names of their own ("Borromeo Suite", "Mirrorcube")
    /// and are shown as written, like hotel names. Add a line here when a new common name appears.
    /// </summary>
    public static class RoomNames
    {
        private static readonly Dictionary<string, string> Ukrainian = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Single Room"] = "Одномісний номер",
            ["Single Room - Non-Smoking"] = "Одномісний номер для некурців",
            ["Single Room with Balcony"] = "Одномісний номер з балконом",
            ["Double Room"] = "Двомісний номер",
            ["Double Room Plus"] = "Двомісний номер «Плюс»",
            ["Double Room with Balcony"] = "Двомісний номер з балконом",
            ["Double Room with Lake View"] = "Двомісний номер з видом на озеро",
            ["Twin Room"] = "Номер із двома ліжками",
            ["Triple Room with Sofa Bed - Non-Smoking"] = "Тримісний номер із розкладним диваном для некурців",
            ["Family Room"] = "Сімейний номер",

            ["Classic Room"] = "Класичний номер",
            ["Classic Twin Room"] = "Класичний номер із двома ліжками",
            ["Standard Double or Twin Room"] = "Стандартний номер з одним або двома ліжками",
            ["Standard King Room"] = "Стандартний номер із великим двоспальним ліжком",
            ["Standard Room - Two Queen Beds"] = "Стандартний номер із двома двоспальними ліжками",
            ["Standard Twin Room - Non-Smoking"] = "Стандартний номер із двома ліжками для некурців",
            ["Superior Room"] = "Покращений номер",
            ["Superior Twin Room"] = "Покращений номер із двома ліжками",
            ["Superior Queen Room"] = "Покращений номер із двоспальним ліжком",
            ["Superior Room with Bathtub"] = "Покращений номер з ванною",
            ["Deluxe Room"] = "Номер делюкс",
            ["Deluxe Twin Room"] = "Номер делюкс із двома ліжками",
            ["Deluxe King Room"] = "Номер делюкс із великим двоспальним ліжком",
            ["Deluxe River View Room"] = "Номер делюкс з видом на річку",
            ["Executive Twin Room"] = "Представницький номер із двома ліжками",
            ["King Room with Lake View"] = "Номер із великим двоспальним ліжком і видом на озеро",

            ["City View Room"] = "Номер з видом на місто",
            ["City View Twin Room"] = "Номер із двома ліжками та видом на місто",
            ["Sea View Room"] = "Номер з видом на море",
            ["Ocean View Room"] = "Номер з видом на океан",
            ["Ocean View Suite"] = "Люкс з видом на океан",
            ["Garden View Room"] = "Номер з видом на сад",
            ["Park View Room"] = "Номер з видом на парк",
            ["Lake View Room"] = "Номер з видом на озеро",
            ["Mountain View Room"] = "Номер з видом на гори",
            ["River View Room"] = "Номер з видом на річку",
            ["Castle View Room"] = "Номер з видом на замок",
            ["Harbour View Room"] = "Номер з видом на гавань",
            ["Lagoon View Room"] = "Номер з видом на лагуну",
            ["Opera View Room"] = "Номер з видом на оперу",
            ["Opera View Suite"] = "Люкс з видом на оперу",
            ["Parliament View Room"] = "Номер з видом на парламент",
            ["Pyramid View Room"] = "Номер з видом на піраміди",
            ["Nile View Room"] = "Номер з видом на Ніл",
            ["Bosphorus View Room"] = "Номер з видом на Босфор",
            ["Falls View Room"] = "Номер з видом на водоспад",
            ["Courtyard Suite"] = "Люкс з видом на внутрішній дворик",
            ["Courtyard Twin Suite"] = "Люкс із двома ліжками та видом на внутрішній дворик",
            ["Waterfront Room"] = "Номер на набережній",
            ["Waterfront Suite"] = "Люкс на набережній",
            ["Tower Room"] = "Номер у вежі",
            ["Tower Twin Room"] = "Номер у вежі з двома ліжками",
            ["Snow Room"] = "Сніжний номер",
            ["Snow Twin Room"] = "Сніжний номер із двома ліжками",
            ["Ice Room"] = "Крижаний номер",
            ["Tree Room"] = "Номер на дереві",

            ["Presidential Suite"] = "Президентський люкс",
            ["Royal Suite"] = "Королівський люкс",
            ["Imperial Suite"] = "Імператорський люкс",
            ["Grand Suite"] = "Гранд-люкс",
            ["Grand Royal Suite"] = "Королівський гранд-люкс",
        };

        /// <summary>The name in the given language, or null to show it as written.</summary>
        public static string? Translate(string? name, string language)
        {
            if (string.IsNullOrWhiteSpace(name) || language != SiteLanguages.Ukrainian) return null;
            return Ukrainian.TryGetValue(name.Trim(), out var translated) ? translated : null;
        }
    }
}
