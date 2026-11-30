// Translations of the portable Cometsnap texts (Settings > General, portable updates). Kept apart from
// Strings.cs so the portable feature stays in one place; L.Table merges it. The English text is the key.

namespace Cometsnap.Core.Localization;

internal static class PortableStrings
{
    private const string UpdatesHere = "Portable Cometsnap updates itself right here: same folder, same settings.";
    private const string StartAgain = "Updated. Start Cometsnap again to use the new version.";
    private const string StartOff = "Off in portable Cometsnap, so it leaves nothing on this PC. Turn it on if this is your own PC.";
    private const string WhereData = "Portable Cometsnap: settings, captures and logs live in the CometsnapData folder next to Cometsnap. Take both along on a USB stick, or delete them and nothing is left behind.";
    private const string OpenData = "Open the CometsnapData folder";

    public static IReadOnlyDictionary<string, string>? Table(string code) => code switch
    {
        "fr" => new Dictionary<string, string>
        {
            [UpdatesHere] = "Cometsnap portable se met à jour sur place : même dossier, mêmes réglages.",
            [StartAgain] = "Mis à jour. Relancez Cometsnap pour utiliser la nouvelle version.",
            [StartOff] = "Désactivé dans Cometsnap portable, pour ne rien laisser sur ce PC. Activez-le si c’est votre propre PC.",
            [WhereData] = "Cometsnap portable : réglages, captures et journaux sont dans le dossier CometsnapData à côté de Cometsnap. Emportez les deux sur une clé USB, ou supprimez-les et il ne reste rien.",
            [OpenData] = "Ouvrir le dossier CometsnapData",
        },
        "de" => new Dictionary<string, string>
        {
            [UpdatesHere] = "Das portable Cometsnap aktualisiert sich direkt hier: gleicher Ordner, gleiche Einstellungen.",
            [StartAgain] = "Aktualisiert. Starten Sie Cometsnap neu, um die neue Version zu nutzen.",
            [StartOff] = "Im portablen Cometsnap aus, damit nichts auf diesem PC zurückbleibt. Schalten Sie es ein, wenn das Ihr eigener PC ist.",
            [WhereData] = "Portables Cometsnap: Einstellungen, Aufnahmen und Protokolle liegen im Ordner CometsnapData neben Cometsnap. Nehmen Sie beides auf einem USB-Stick mit, oder löschen Sie es und nichts bleibt zurück.",
            [OpenData] = "Ordner CometsnapData öffnen",
        },
        "it" => new Dictionary<string, string>
        {
            [UpdatesHere] = "Cometsnap portatile si aggiorna qui: stessa cartella, stesse impostazioni.",
            [StartAgain] = "Aggiornato. Riavvia Cometsnap per usare la nuova versione.",
            [StartOff] = "Disattivato in Cometsnap portatile, così non lascia nulla su questo PC. Attivalo se è il tuo PC.",
            [WhereData] = "Cometsnap portatile: impostazioni, catture e log stanno nella cartella CometsnapData accanto a Cometsnap. Porta entrambi su una chiavetta USB, oppure eliminali e non resta nulla.",
            [OpenData] = "Apri la cartella CometsnapData",
        },
        "es" => new Dictionary<string, string>
        {
            [UpdatesHere] = "Cometsnap portátil se actualiza aquí mismo: misma carpeta, mismos ajustes.",
            [StartAgain] = "Actualizado. Vuelve a abrir Cometsnap para usar la nueva versión.",
            [StartOff] = "Desactivado en Cometsnap portátil, para no dejar nada en este PC. Actívalo si es tu propio PC.",
            [WhereData] = "Cometsnap portátil: los ajustes, capturas y registros están en la carpeta CometsnapData junto a Cometsnap. Llévalos en una memoria USB, o bórralos y no queda nada.",
            [OpenData] = "Abrir la carpeta CometsnapData",
        },
        "pt" => new Dictionary<string, string>
        {
            [UpdatesHere] = "O Cometsnap portátil se atualiza aqui mesmo: mesma pasta, mesmas configurações.",
            [StartAgain] = "Atualizado. Abra o Cometsnap de novo para usar a nova versão.",
            [StartOff] = "Desligado no Cometsnap portátil, para não deixar nada neste PC. Ligue se este for o seu PC.",
            [WhereData] = "Cometsnap portátil: configurações, capturas e registros ficam na pasta CometsnapData ao lado do Cometsnap. Leve os dois num pen drive, ou apague-os e nada fica para trás.",
            [OpenData] = "Abrir a pasta CometsnapData",
        },
        "zh" => new Dictionary<string, string>
        {
            [UpdatesHere] = "便携版 Cometsnap 就地更新：文件夹不变，设置不变。",
            [StartAgain] = "已更新。重新启动 Cometsnap 即可使用新版本。",
            [StartOff] = "便携版 Cometsnap 默认关闭此项，不在这台电脑上留下任何东西。如果这是你自己的电脑，可以打开。",
            [WhereData] = "便携版 Cometsnap：设置、截图和日志都保存在 Cometsnap 旁边的 CometsnapData 文件夹里。可以一起放进 U 盘带走，删掉它们就什么都不会留下。",
            [OpenData] = "打开 CometsnapData 文件夹",
        },
        "hi" => new Dictionary<string, string>
        {
            [UpdatesHere] = "पोर्टेबल Cometsnap यहीं अपडेट हो जाता है: वही फ़ोल्डर, वही सेटिंग्स।",
            [StartAgain] = "अपडेट हो गया। नया वर्शन इस्तेमाल करने के लिए Cometsnap फिर से शुरू करें।",
            [StartOff] = "पोर्टेबल Cometsnap में यह बंद रहता है, ताकि इस PC पर कुछ न छूटे। अगर यह आपका अपना PC है तो इसे चालू करें।",
            [WhereData] = "पोर्टेबल Cometsnap: सेटिंग्स, कैप्चर और लॉग Cometsnap के बगल वाले CometsnapData फ़ोल्डर में रहते हैं। दोनों को USB स्टिक पर साथ ले जाएँ, या इन्हें मिटा दें और कुछ भी पीछे नहीं छूटता।",
            [OpenData] = "CometsnapData फ़ोल्डर खोलें",
        },
        _ => null,
    };
}
