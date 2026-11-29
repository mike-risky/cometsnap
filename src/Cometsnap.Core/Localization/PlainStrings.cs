// Minimal mode wording: plain replacements for the playful, spacey texts.
// The English text of the normal app is the key; the values are in L.Languages order:
// en, fr, de, it, es, pt, zh, hi. Keep the {0} placeholders.

namespace Cometsnap.Core.Localization;

public static class PlainStrings
{
    private static readonly string[] Order = { "en", "fr", "de", "it", "es", "pt", "zh", "hi" };

    internal static readonly IReadOnlyDictionary<string, string[]> All = new Dictionary<string, string[]>
    {
        ["Cometsnap is ready"] = new[]
        {
            "Cometsnap is ready", "Cometsnap est prêt", "Cometsnap ist bereit", "Cometsnap è pronto",
            "Cometsnap está listo", "O Cometsnap está pronto", "Cometsnap 已就绪", "Cometsnap तैयार है",
        },
        ["MISSION CONTROL"] = new[]
        {
            "Settings", "Paramètres", "Einstellungen", "Impostazioni",
            "Ajustes", "Configurações", "设置", "सेटिंग्स",
        },
        ["Mission briefing"] = new[]
        {
            "How it works", "Comment ça marche", "So funktioniert’s", "Come funziona",
            "Cómo funciona", "Como funciona", "使用方法", "यह कैसे काम करता है",
        },
        ["Constellation"] = new[]
        {
            "Connect steps", "Relier les étapes", "Schritte verbinden", "Collega i passaggi",
            "Unir pasos", "Ligar passos", "连接步骤", "चरण जोड़ें",
        },
        ["Join the numbered steps with faint star lines"] = new[]
        {
            "Join the numbered steps with thin lines", "Relie les étapes numérotées par des lignes fines",
            "Verbindet die nummerierten Schritte mit dünnen Linien", "Unisce i passaggi numerati con linee sottili",
            "Une los pasos numerados con líneas finas", "Liga os passos numerados com linhas finas",
            "用细线连接编号步骤", "क्रमांकित चरणों को पतली रेखाओं से जोड़ें",
        },
        ["Constellation on: steps are joined by star lines"] = new[]
        {
            "Connect steps on: steps are joined by lines", "Relier les étapes activé : les étapes sont reliées par des lignes",
            "Schritte verbinden an: die Schritte sind mit Linien verbunden", "Collega i passaggi attivo: i passaggi sono uniti da linee",
            "Unir pasos activado: los pasos se unen con líneas", "Ligar passos ativado: os passos são ligados por linhas",
            "连接步骤已开启：步骤之间以线条相连", "चरण जोड़ें चालू: चरण रेखाओं से जुड़े हैं",
        },
        ["Constellation off"] = new[]
        {
            "Connect steps off", "Relier les étapes désactivé", "Schritte verbinden aus", "Collega i passaggi disattivato",
            "Unir pasos desactivado", "Ligar passos desativado", "连接步骤已关闭", "चरण जोड़ें बंद",
        },
        ["A soft click when a capture lands."] = new[]
        {
            "A soft click when a capture is taken.", "Un petit clic à chaque capture.", "Ein leises Klicken bei jeder Aufnahme.",
            "Un clic leggero a ogni cattura.", "Un clic suave en cada captura.", "Um clique suave a cada captura.",
            "截图时发出轻轻的咔嗒声。", "कैप्चर होने पर हल्की क्लिक की आवाज़।",
        },
        ["Where should your captures land?"] = new[]
        {
            "Where should your captures be saved?", "Où enregistrer vos captures ?", "Wo sollen deine Aufnahmen gespeichert werden?",
            "Dove salvare le catture?", "¿Dónde guardar tus capturas?", "Onde salvar suas capturas?",
            "截图保存到哪里？", "आपके कैप्चर कहाँ सेव हों?",
        },
        ["The crosshair, frames, loupe and size tag, in the comet's colors."] = new[]
        {
            "Colors of the crosshair, frames, loupe and size tag.", "Couleurs du viseur, des cadres, de la loupe et de l’étiquette de taille.",
            "Farben von Fadenkreuz, Rahmen, Lupe und Größenanzeige.", "Colori del mirino, delle cornici, della lente e dell’etichetta delle dimensioni.",
            "Colores de la cruz, los marcos, la lupa y la etiqueta de tamaño.", "Cores da mira, das molduras, da lupa e da etiqueta de tamanho.",
            "十字准线、边框、放大镜和尺寸标签的颜色。", "क्रॉसहेयर, फ़्रेम, लूप और आकार टैग के रंग।",
        },
        ["Comet blue"] = new[] { "Blue", "Bleu", "Blau", "Blu", "Azul", "Azul", "蓝色", "नीला" },
        ["Sun yellow"] = new[] { "Yellow", "Jaune", "Gelb", "Giallo", "Amarillo", "Amarelo", "黄色", "पीला" },
        ["Flame orange"] = new[] { "Orange", "Orange", "Orange", "Arancione", "Naranja", "Laranja", "橙色", "नारंगी" },
        ["Stardust"] = new[] { "Lavender", "Lavande", "Lavendel", "Lavanda", "Lavanda", "Lavanda", "淡紫色", "लैवेंडर" },
        ["Comet"] = new[] { "Glow", "Halo", "Schein", "Alone", "Halo", "Halo", "光晕", "चमक" },
        ["Deep space"] = new[] { "Dark", "Sombre", "Dunkel", "Scuro", "Oscuro", "Escuro", "深色", "गहरा" },
        ["A free, fun and snappy screenshot tool for Windows."] = new[]
        {
            "A free, fast screenshot tool for Windows.", "Un outil de capture d’écran gratuit et rapide, pour Windows.",
            "Ein kostenloses, schnelles Screenshot-Tool für Windows.", "Uno strumento di cattura dello schermo gratuito e veloce, per Windows.",
            "Una herramienta de capturas de pantalla gratuita y rápida para Windows.", "Uma ferramenta de captura de tela gratuita e rápida para Windows.",
            "一款免费、快速的 Windows 截图工具。", "Windows के लिए एक मुफ़्त, तेज़ स्क्रीनशॉट टूल।",
        },
        ["Press Print Screen and grab something!"] = new[]
        {
            "Press Print Screen to capture.", "Appuyez sur Impr. écran pour capturer.", "Drück die Druck-Taste für eine Aufnahme.",
            "Premi Stamp per catturare.", "Pulsa Impr Pant para capturar.", "Aperte Print Screen para capturar.",
            "按 Print Screen 键截图。", "कैप्चर करने के लिए Print Screen दबाएँ।",
        },
    };

    /// <summary>The plain wording of a text in a language, or null when the text has none.</summary>
    public static string? Get(string english, string language)
    {
        if (!All.TryGetValue(english, out var values)) return null;
        var i = Array.IndexOf(Order, language);
        return values[i < 0 ? 0 : i];
    }
}
