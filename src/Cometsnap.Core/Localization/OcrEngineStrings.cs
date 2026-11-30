// Translations of the text recognition engine choice (Settings > Capturing: Windows OCR or OneOCR).
// Kept apart from Strings.cs so the feature stays in one place; L.Table merges it. The English text is the key.
// Keep the {0} placeholders. Tone: friendly, always clear.

namespace Cometsnap.Core.Localization;

internal static class OcrEngineStrings
{
    public static IReadOnlyDictionary<string, string>? Table(string code) => code switch
    {
        "fr" => French,
        "de" => German,
        "it" => Italian,
        "es" => Spanish,
        "pt" => Portuguese,
        "zh" => Chinese,
        "hi" => Hindi,
        _ => null,
    };

    public static readonly IReadOnlyDictionary<string, string> French = new Dictionary<string, string>
    {
        ["Windows OCR (OneOCR didn't run)"] = "OCR de Windows (OneOCR n’a pas tourné)",
        ["OneOCR didn't run last time, so Windows OCR read instead: {0}"] = "OneOCR n’a pas tourné la dernière fois, l’OCR de Windows a lu à sa place : {0}",
        ["Text recognition (Copy text)"] = "Reconnaissance de texte (Copier le texte)",
        ["OneOCR is the engine inside Windows 11's Snipping Tool. It reads handwriting and tricky text better. If it can't run, Windows OCR reads instead."] = "OneOCR est le moteur de l’Outil Capture de Windows 11. Il lit mieux l’écriture manuscrite et les textes difficiles. S’il ne peut pas tourner, l’OCR de Windows prend le relais.",
        ["Windows OCR"] = "OCR de Windows",
        ["OneOCR (Snipping Tool)"] = "OneOCR (Outil Capture)",
        ["Copying from Snipping Tool…"] = "Copie depuis l’Outil Capture…",
        ["✓ Ready: {0}"] = "✓ Prêt : {0}",
        ["Not set up yet. Copy it from Snipping Tool, or choose a folder that holds oneocr.dll, oneocr.onemodel and onnxruntime.dll."] = "Pas encore installé. Copiez-le depuis l’Outil Capture, ou choisissez un dossier qui contient oneocr.dll, oneocr.onemodel et onnxruntime.dll.",
        ["Copy from Snipping Tool"] = "Copier depuis l’Outil Capture",
        ["Choose folder…"] = "Choisir un dossier…",
        ["Pick the folder with oneocr.dll, oneocr.onemodel and onnxruntime.dll"] = "Choisissez le dossier avec oneocr.dll, oneocr.onemodel et onnxruntime.dll",
        ["This folder doesn't have all three files: oneocr.dll, oneocr.onemodel and onnxruntime.dll."] = "Ce dossier n’a pas les trois fichiers : oneocr.dll, oneocr.onemodel et onnxruntime.dll.",
        ["Snipping Tool isn't installed. Get it from the Microsoft Store, then press Copy from Snipping Tool. You can uninstall it afterwards: Cometsnap keeps its own copy."] = "L’Outil Capture n’est pas installé. Installez-le depuis le Microsoft Store, puis cliquez sur Copier depuis l’Outil Capture. Vous pourrez le désinstaller ensuite : Cometsnap garde sa propre copie.",
        ["Get Snipping Tool (Microsoft Store)"] = "Installer l’Outil Capture (Microsoft Store)",
        ["Windows didn't let Cometsnap read Snipping Tool's folder. Choose a folder that holds the three files instead."] = "Windows n’a pas laissé Cometsnap lire le dossier de l’Outil Capture. Choisissez plutôt un dossier qui contient les trois fichiers.",
        ["The copy didn't work. Try again, or choose a folder that holds the three files."] = "La copie n’a pas marché. Réessayez, ou choisissez un dossier qui contient les trois fichiers.",
    };

    public static readonly IReadOnlyDictionary<string, string> German = new Dictionary<string, string>
    {
        ["Windows OCR (OneOCR didn't run)"] = "Windows-OCR (OneOCR lief nicht)",
        ["OneOCR didn't run last time, so Windows OCR read instead: {0}"] = "OneOCR lief beim letzten Mal nicht, deshalb hat die Windows-OCR gelesen: {0}",
        ["Text recognition (Copy text)"] = "Texterkennung (Text kopieren)",
        ["OneOCR is the engine inside Windows 11's Snipping Tool. It reads handwriting and tricky text better. If it can't run, Windows OCR reads instead."] = "OneOCR ist die Engine im Snipping Tool von Windows 11. Sie liest Handschrift und schwierigen Text besser. Läuft sie nicht, liest die Windows-OCR.",
        ["Windows OCR"] = "Windows-OCR",
        ["OneOCR (Snipping Tool)"] = "OneOCR (Snipping Tool)",
        ["Copying from Snipping Tool…"] = "Wird aus dem Snipping Tool kopiert…",
        ["✓ Ready: {0}"] = "✓ Bereit: {0}",
        ["Not set up yet. Copy it from Snipping Tool, or choose a folder that holds oneocr.dll, oneocr.onemodel and onnxruntime.dll."] = "Noch nicht eingerichtet. Kopieren Sie es aus dem Snipping Tool oder wählen Sie einen Ordner mit oneocr.dll, oneocr.onemodel und onnxruntime.dll.",
        ["Copy from Snipping Tool"] = "Aus dem Snipping Tool kopieren",
        ["Choose folder…"] = "Ordner wählen…",
        ["Pick the folder with oneocr.dll, oneocr.onemodel and onnxruntime.dll"] = "Wählen Sie den Ordner mit oneocr.dll, oneocr.onemodel und onnxruntime.dll",
        ["This folder doesn't have all three files: oneocr.dll, oneocr.onemodel and onnxruntime.dll."] = "In diesem Ordner fehlen Dateien. Nötig sind oneocr.dll, oneocr.onemodel und onnxruntime.dll.",
        ["Snipping Tool isn't installed. Get it from the Microsoft Store, then press Copy from Snipping Tool. You can uninstall it afterwards: Cometsnap keeps its own copy."] = "Das Snipping Tool ist nicht installiert. Holen Sie es aus dem Microsoft Store und klicken Sie dann auf „Aus dem Snipping Tool kopieren“. Danach können Sie es wieder deinstallieren: Cometsnap behält eine eigene Kopie.",
        ["Get Snipping Tool (Microsoft Store)"] = "Snipping Tool holen (Microsoft Store)",
        ["Windows didn't let Cometsnap read Snipping Tool's folder. Choose a folder that holds the three files instead."] = "Windows hat Cometsnap den Ordner des Snipping Tools nicht lesen lassen. Wählen Sie stattdessen einen Ordner mit den drei Dateien.",
        ["The copy didn't work. Try again, or choose a folder that holds the three files."] = "Das Kopieren hat nicht geklappt. Versuchen Sie es noch einmal oder wählen Sie einen Ordner mit den drei Dateien.",
    };

    public static readonly IReadOnlyDictionary<string, string> Italian = new Dictionary<string, string>
    {
        ["Windows OCR (OneOCR didn't run)"] = "OCR di Windows (OneOCR non è partito)",
        ["OneOCR didn't run last time, so Windows OCR read instead: {0}"] = "L’ultima volta OneOCR non è partito, quindi ha letto l’OCR di Windows: {0}",
        ["Text recognition (Copy text)"] = "Riconoscimento del testo (Copia testo)",
        ["OneOCR is the engine inside Windows 11's Snipping Tool. It reads handwriting and tricky text better. If it can't run, Windows OCR reads instead."] = "OneOCR è il motore dello Strumento di cattura di Windows 11. Legge meglio la scrittura a mano e i testi difficili. Se non può funzionare, legge l’OCR di Windows.",
        ["Windows OCR"] = "OCR di Windows",
        ["OneOCR (Snipping Tool)"] = "OneOCR (Strumento di cattura)",
        ["Copying from Snipping Tool…"] = "Copia dallo Strumento di cattura…",
        ["✓ Ready: {0}"] = "✓ Pronto: {0}",
        ["Not set up yet. Copy it from Snipping Tool, or choose a folder that holds oneocr.dll, oneocr.onemodel and onnxruntime.dll."] = "Non ancora configurato. Copialo dallo Strumento di cattura, oppure scegli una cartella che contiene oneocr.dll, oneocr.onemodel e onnxruntime.dll.",
        ["Copy from Snipping Tool"] = "Copia dallo Strumento di cattura",
        ["Choose folder…"] = "Scegli cartella…",
        ["Pick the folder with oneocr.dll, oneocr.onemodel and onnxruntime.dll"] = "Scegli la cartella con oneocr.dll, oneocr.onemodel e onnxruntime.dll",
        ["This folder doesn't have all three files: oneocr.dll, oneocr.onemodel and onnxruntime.dll."] = "In questa cartella mancano dei file: servono oneocr.dll, oneocr.onemodel e onnxruntime.dll.",
        ["Snipping Tool isn't installed. Get it from the Microsoft Store, then press Copy from Snipping Tool. You can uninstall it afterwards: Cometsnap keeps its own copy."] = "Lo Strumento di cattura non è installato. Installalo dal Microsoft Store, poi premi Copia dallo Strumento di cattura. Dopo puoi disinstallarlo: Cometsnap ne tiene una copia.",
        ["Get Snipping Tool (Microsoft Store)"] = "Installa lo Strumento di cattura (Microsoft Store)",
        ["Windows didn't let Cometsnap read Snipping Tool's folder. Choose a folder that holds the three files instead."] = "Windows non ha permesso a Cometsnap di leggere la cartella dello Strumento di cattura. Scegli invece una cartella che contiene i tre file.",
        ["The copy didn't work. Try again, or choose a folder that holds the three files."] = "La copia non è riuscita. Riprova, oppure scegli una cartella che contiene i tre file.",
    };

    public static readonly IReadOnlyDictionary<string, string> Spanish = new Dictionary<string, string>
    {
        ["Windows OCR (OneOCR didn't run)"] = "OCR de Windows (OneOCR no funcionó)",
        ["OneOCR didn't run last time, so Windows OCR read instead: {0}"] = "La última vez OneOCR no funcionó, así que leyó el OCR de Windows: {0}",
        ["Text recognition (Copy text)"] = "Reconocimiento de texto (Copiar texto)",
        ["OneOCR is the engine inside Windows 11's Snipping Tool. It reads handwriting and tricky text better. If it can't run, Windows OCR reads instead."] = "OneOCR es el motor de la Herramienta Recortes de Windows 11. Lee mejor la escritura a mano y los textos difíciles. Si no puede funcionar, lee el OCR de Windows.",
        ["Windows OCR"] = "OCR de Windows",
        ["OneOCR (Snipping Tool)"] = "OneOCR (Herramienta Recortes)",
        ["Copying from Snipping Tool…"] = "Copiando desde Recortes…",
        ["✓ Ready: {0}"] = "✓ Listo: {0}",
        ["Not set up yet. Copy it from Snipping Tool, or choose a folder that holds oneocr.dll, oneocr.onemodel and onnxruntime.dll."] = "Aún no está configurado. Cópialo desde la Herramienta Recortes, o elige una carpeta que tenga oneocr.dll, oneocr.onemodel y onnxruntime.dll.",
        ["Copy from Snipping Tool"] = "Copiar desde Recortes",
        ["Choose folder…"] = "Elegir carpeta…",
        ["Pick the folder with oneocr.dll, oneocr.onemodel and onnxruntime.dll"] = "Elige la carpeta con oneocr.dll, oneocr.onemodel y onnxruntime.dll",
        ["This folder doesn't have all three files: oneocr.dll, oneocr.onemodel and onnxruntime.dll."] = "A esta carpeta le faltan archivos: hacen falta oneocr.dll, oneocr.onemodel y onnxruntime.dll.",
        ["Snipping Tool isn't installed. Get it from the Microsoft Store, then press Copy from Snipping Tool. You can uninstall it afterwards: Cometsnap keeps its own copy."] = "La Herramienta Recortes no está instalada. Instálala desde Microsoft Store y pulsa Copiar desde Recortes. Después puedes desinstalarla: Cometsnap guarda su propia copia.",
        ["Get Snipping Tool (Microsoft Store)"] = "Instalar Recortes (Microsoft Store)",
        ["Windows didn't let Cometsnap read Snipping Tool's folder. Choose a folder that holds the three files instead."] = "Windows no dejó que Cometsnap leyera la carpeta de Recortes. Elige mejor una carpeta que tenga los tres archivos.",
        ["The copy didn't work. Try again, or choose a folder that holds the three files."] = "La copia no funcionó. Inténtalo de nuevo, o elige una carpeta que tenga los tres archivos.",
    };

    public static readonly IReadOnlyDictionary<string, string> Portuguese = new Dictionary<string, string>
    {
        ["Windows OCR (OneOCR didn't run)"] = "OCR do Windows (o OneOCR não rodou)",
        ["OneOCR didn't run last time, so Windows OCR read instead: {0}"] = "Da última vez o OneOCR não rodou, então o OCR do Windows leu no lugar: {0}",
        ["Text recognition (Copy text)"] = "Reconhecimento de texto (Copiar texto)",
        ["OneOCR is the engine inside Windows 11's Snipping Tool. It reads handwriting and tricky text better. If it can't run, Windows OCR reads instead."] = "OneOCR é o motor da Ferramenta de Captura do Windows 11. Lê melhor a escrita à mão e textos difíceis. Se não puder rodar, o OCR do Windows lê no lugar.",
        ["Windows OCR"] = "OCR do Windows",
        ["OneOCR (Snipping Tool)"] = "OneOCR (Ferramenta de Captura)",
        ["Copying from Snipping Tool…"] = "Copiando da Ferramenta de Captura…",
        ["✓ Ready: {0}"] = "✓ Pronto: {0}",
        ["Not set up yet. Copy it from Snipping Tool, or choose a folder that holds oneocr.dll, oneocr.onemodel and onnxruntime.dll."] = "Ainda não configurado. Copie da Ferramenta de Captura, ou escolha uma pasta que tenha oneocr.dll, oneocr.onemodel e onnxruntime.dll.",
        ["Copy from Snipping Tool"] = "Copiar da Ferramenta de Captura",
        ["Choose folder…"] = "Escolher pasta…",
        ["Pick the folder with oneocr.dll, oneocr.onemodel and onnxruntime.dll"] = "Escolha a pasta com oneocr.dll, oneocr.onemodel e onnxruntime.dll",
        ["This folder doesn't have all three files: oneocr.dll, oneocr.onemodel and onnxruntime.dll."] = "Faltam arquivos nesta pasta: são necessários oneocr.dll, oneocr.onemodel e onnxruntime.dll.",
        ["Snipping Tool isn't installed. Get it from the Microsoft Store, then press Copy from Snipping Tool. You can uninstall it afterwards: Cometsnap keeps its own copy."] = "A Ferramenta de Captura não está instalada. Instale pela Microsoft Store e clique em Copiar da Ferramenta de Captura. Depois pode desinstalá-la: o Cometsnap guarda a sua própria cópia.",
        ["Get Snipping Tool (Microsoft Store)"] = "Instalar a Ferramenta de Captura (Microsoft Store)",
        ["Windows didn't let Cometsnap read Snipping Tool's folder. Choose a folder that holds the three files instead."] = "O Windows não deixou o Cometsnap ler a pasta da Ferramenta de Captura. Escolha uma pasta que tenha os três arquivos.",
        ["The copy didn't work. Try again, or choose a folder that holds the three files."] = "A cópia não deu certo. Tente de novo, ou escolha uma pasta que tenha os três arquivos.",
    };

    public static readonly IReadOnlyDictionary<string, string> Chinese = new Dictionary<string, string>
    {
        ["Windows OCR (OneOCR didn't run)"] = "Windows OCR（OneOCR 未运行）",
        ["OneOCR didn't run last time, so Windows OCR read instead: {0}"] = "上次 OneOCR 未运行，已改用 Windows OCR 识别：{0}",
        ["Text recognition (Copy text)"] = "文字识别（复制文字）",
        ["OneOCR is the engine inside Windows 11's Snipping Tool. It reads handwriting and tricky text better. If it can't run, Windows OCR reads instead."] = "OneOCR 是 Windows 11 截图工具内置的识别引擎，更擅长识别手写和难认的文字。如果它无法运行，会自动改用 Windows OCR。",
        ["Windows OCR"] = "Windows OCR",
        ["OneOCR (Snipping Tool)"] = "OneOCR（截图工具）",
        ["Copying from Snipping Tool…"] = "正在从截图工具复制…",
        ["✓ Ready: {0}"] = "✓ 已就绪：{0}",
        ["Not set up yet. Copy it from Snipping Tool, or choose a folder that holds oneocr.dll, oneocr.onemodel and onnxruntime.dll."] = "尚未设置。请从截图工具复制，或选择一个包含 oneocr.dll、oneocr.onemodel 和 onnxruntime.dll 的文件夹。",
        ["Copy from Snipping Tool"] = "从截图工具复制",
        ["Choose folder…"] = "选择文件夹…",
        ["Pick the folder with oneocr.dll, oneocr.onemodel and onnxruntime.dll"] = "选择包含 oneocr.dll、oneocr.onemodel 和 onnxruntime.dll 的文件夹",
        ["This folder doesn't have all three files: oneocr.dll, oneocr.onemodel and onnxruntime.dll."] = "这个文件夹缺少文件：需要 oneocr.dll、oneocr.onemodel 和 onnxruntime.dll。",
        ["Snipping Tool isn't installed. Get it from the Microsoft Store, then press Copy from Snipping Tool. You can uninstall it afterwards: Cometsnap keeps its own copy."] = "未安装截图工具。请从 Microsoft Store 安装，然后点击“从截图工具复制”。之后可以卸载它：Cometsnap 会保留自己的副本。",
        ["Get Snipping Tool (Microsoft Store)"] = "获取截图工具（Microsoft Store）",
        ["Windows didn't let Cometsnap read Snipping Tool's folder. Choose a folder that holds the three files instead."] = "Windows 不允许 Cometsnap 读取截图工具的文件夹。请改为选择一个包含这三个文件的文件夹。",
        ["The copy didn't work. Try again, or choose a folder that holds the three files."] = "复制失败。请重试，或选择一个包含这三个文件的文件夹。",
    };

    public static readonly IReadOnlyDictionary<string, string> Hindi = new Dictionary<string, string>
    {
        ["Windows OCR (OneOCR didn't run)"] = "Windows OCR (OneOCR नहीं चला)",
        ["OneOCR didn't run last time, so Windows OCR read instead: {0}"] = "पिछली बार OneOCR नहीं चला, इसलिए Windows OCR ने पढ़ा: {0}",
        ["Text recognition (Copy text)"] = "टेक्स्ट पहचान (टेक्स्ट कॉपी करें)",
        ["OneOCR is the engine inside Windows 11's Snipping Tool. It reads handwriting and tricky text better. If it can't run, Windows OCR reads instead."] = "OneOCR, Windows 11 के Snipping Tool के अंदर का इंजन है। यह हाथ की लिखावट और मुश्किल टेक्स्ट बेहतर पढ़ता है। अगर यह नहीं चल पाता, तो Windows OCR पढ़ता है।",
        ["Windows OCR"] = "Windows OCR",
        ["OneOCR (Snipping Tool)"] = "OneOCR (Snipping Tool)",
        ["Copying from Snipping Tool…"] = "Snipping Tool से कॉपी हो रहा है…",
        ["✓ Ready: {0}"] = "✓ तैयार: {0}",
        ["Not set up yet. Copy it from Snipping Tool, or choose a folder that holds oneocr.dll, oneocr.onemodel and onnxruntime.dll."] = "अभी सेट नहीं है। इसे Snipping Tool से कॉपी करें, या ऐसा फ़ोल्डर चुनें जिसमें oneocr.dll, oneocr.onemodel और onnxruntime.dll हों।",
        ["Copy from Snipping Tool"] = "Snipping Tool से कॉपी करें",
        ["Choose folder…"] = "फ़ोल्डर चुनें…",
        ["Pick the folder with oneocr.dll, oneocr.onemodel and onnxruntime.dll"] = "oneocr.dll, oneocr.onemodel और onnxruntime.dll वाला फ़ोल्डर चुनें",
        ["This folder doesn't have all three files: oneocr.dll, oneocr.onemodel and onnxruntime.dll."] = "इस फ़ोल्डर में तीनों फ़ाइलें नहीं हैं: oneocr.dll, oneocr.onemodel और onnxruntime.dll।",
        ["Snipping Tool isn't installed. Get it from the Microsoft Store, then press Copy from Snipping Tool. You can uninstall it afterwards: Cometsnap keeps its own copy."] = "Snipping Tool इंस्टॉल नहीं है। इसे Microsoft Store से लें, फिर Snipping Tool से कॉपी करें दबाएँ। बाद में आप इसे अनइंस्टॉल कर सकते हैं: Cometsnap अपनी कॉपी रखता है।",
        ["Get Snipping Tool (Microsoft Store)"] = "Snipping Tool लें (Microsoft Store)",
        ["Windows didn't let Cometsnap read Snipping Tool's folder. Choose a folder that holds the three files instead."] = "Windows ने Cometsnap को Snipping Tool का फ़ोल्डर पढ़ने नहीं दिया। इसकी जगह ऐसा फ़ोल्डर चुनें जिसमें तीनों फ़ाइलें हों।",
        ["The copy didn't work. Try again, or choose a folder that holds the three files."] = "कॉपी नहीं हो पाया। फिर से कोशिश करें, या ऐसा फ़ोल्डर चुनें जिसमें तीनों फ़ाइलें हों।",
    };
}
