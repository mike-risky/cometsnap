// Run in the cometsnap.com app root when the first GPL version is released:  node apply.mjs [folder, default "src"]
// Switches every MIT mention to GPL v3 (8 languages) and adds the capture entries to the "latest" changelog block.
// Afterwards: rename "latest" to the version as usual, build, checkpoint, deploy.
import fs from "node:fs"; import path from "node:path";
const root = process.argv[2] ?? "src";
const whole = { // the "short and generous" cards say things that are only true of MIT
  "guides/en.js": ["GPL v3 licensed", "Use it at home, at work, anywhere. Fork it, tweak it, ship it. If you share your version, share its source code too, so it stays free for everyone."],
  "guides/fr.js": ["Licence GPL v3", "Utilisez-le à la maison, au travail, partout. Forkez, modifiez, publiez. Si vous partagez votre version, partagez aussi son code source : il reste ainsi libre pour tous."],
  "guides/de.js": ["GPL-v3-Lizenz", "Nutze es zu Hause, im Job, überall. Forken, anpassen, veröffentlichen. Wenn du deine Version weitergibst, gib auch den Quellcode weiter, damit es für alle frei bleibt."],
  "guides/it.js": ["Licenza GPL v3", "Usalo a casa, al lavoro, ovunque. Fai un fork, modificalo, pubblicalo. Se condividi la tua versione, condividi anche il codice sorgente, così resta libero per tutti."],
  "locales/es.js": ["Licencia GPL v3", "Úsala en casa, en el trabajo, donde quieras. Haz un fork, ajústala, publícala. Si compartes tu versión, comparte también su código fuente, para que siga siendo libre para todos."],
  "locales/pt.js": ["Licença GPL v3", "Use em casa, no trabalho, onde quiser. Faça fork, ajuste, publique. Se compartilhar sua versão, compartilhe também o código-fonte, para que continue livre para todos."],
  "locales/zh.js": ["GPL v3 许可证", "在家用、在公司用，随处可用。Fork、修改、发布都行。如果你分享自己的版本，也请一并公开源代码，让它对所有人保持自由。"],
  "locales/hi.js": ["GPL v3 लाइसेंस", "इसे घर पर, काम पर, कहीं भी इस्तेमाल करें। Fork करें, बदलें, शिप करें। अपना वर्ज़न साझा करें तो उसका सोर्स कोड भी साझा करें, ताकि यह सबके लिए मुक्त रहे।"],
};
const news = {
  en: [["fixed", "A sturdier capture on Windows", "On Windows, every capture now opens in a brand-new window that covers all your screens and can't be moved or shrunk. A pointer locked to one screen is freed, and a slow app or a busy clipboard no longer holds you up."], ["better", "Now under the GNU GPL v3", "Cometsnap stays free and open source. The Windows capture builds on code from ShareX, which uses the same license."]],
  fr: [["fixed", "Une capture plus solide sur Windows", "Sur Windows, chaque capture s'ouvre dans une toute nouvelle fenêtre qui couvre tous vos écrans et ne peut être ni déplacée ni réduite. Un pointeur coincé sur un écran est libéré, et une app lente ou un presse-papiers occupé ne vous retient plus."], ["better", "Désormais sous GNU GPL v3", "Cometsnap reste gratuit et open source. La capture Windows s'appuie sur du code de ShareX, qui utilise la même licence."]],
  de: [["fixed", "Eine robustere Aufnahme unter Windows", "Unter Windows öffnet jede Aufnahme jetzt ein ganz neues Fenster, das alle Bildschirme abdeckt und sich nicht verschieben oder verkleinern lässt. Ein auf einem Bildschirm festgehaltener Mauszeiger wird befreit, und eine langsame App oder eine belegte Zwischenablage hält dich nicht mehr auf."], ["better", "Jetzt unter der GNU GPL v3", "Cometsnap bleibt kostenlos und Open Source. Die Windows-Aufnahme baut auf Code von ShareX auf, das dieselbe Lizenz nutzt."]],
  it: [["fixed", "Una cattura più solida su Windows", "Su Windows ogni cattura si apre in una finestra nuova che copre tutti gli schermi e non può essere spostata o rimpicciolita. Un puntatore bloccato su uno schermo viene liberato, e un'app lenta o gli appunti occupati non ti fermano più."], ["better", "Ora con licenza GNU GPL v3", "Cometsnap resta gratis e open source. La cattura su Windows si basa su codice di ShareX, che usa la stessa licenza."]],
  es: [["fixed", "Una captura más sólida en Windows", "En Windows, cada captura se abre en una ventana nueva que cubre todas tus pantallas y no se puede mover ni encoger. Un puntero atrapado en una pantalla queda libre, y una app lenta o un portapapeles ocupado ya no te frenan."], ["better", "Ahora con licencia GNU GPL v3", "Cometsnap sigue siendo gratis y de código abierto. La captura en Windows se basa en código de ShareX, que usa la misma licencia."]],
  pt: [["fixed", "Uma captura mais robusta no Windows", "No Windows, cada captura abre em uma janela nova que cobre todas as suas telas e não pode ser movida nem encolhida. Um ponteiro preso em uma tela é liberado, e um app lento ou a área de transferência ocupada não seguram mais você."], ["better", "Agora sob a GNU GPL v3", "O Cometsnap continua grátis e de código aberto. A captura no Windows usa código do ShareX, que tem a mesma licença."]],
  zh: [["fixed", "更稳固的 Windows 截图", "在 Windows 上，每次截图都会打开一个全新的窗口，覆盖所有屏幕，且无法被移动或缩小。被锁在某个屏幕上的指针会被释放，缓慢的应用或被占用的剪贴板也不再拖住你。"], ["better", "现采用 GNU GPL v3 许可证", "Cometsnap 依然免费开源。Windows 截图部分基于 ShareX 的代码，二者使用相同的许可证。"]],
  hi: [["fixed", "Windows पर ज़्यादा मज़बूत कैप्चर", "Windows पर हर कैप्चर अब एक बिल्कुल नई विंडो में खुलता है, जो आपकी सभी स्क्रीन को ढकती है और जिसे हिलाया या छोटा नहीं किया जा सकता। एक स्क्रीन पर अटका पॉइंटर छूट जाता है, और कोई धीमा ऐप या व्यस्त क्लिपबोर्ड आपको नहीं रोकता।"], ["better", "अब GNU GPL v3 के तहत", "Cometsnap मुफ़्त और ओपन सोर्स ही रहेगा। Windows कैप्चर ShareX के कोड पर आधारित है, जिसका लाइसेंस यही है।"]],
};
const lib = path.join(root, "lib"); let changed = 0;
for (const rel of fs.readdirSync(lib, { recursive: true })) {
  const f = path.join(lib, rel); if (!f.endsWith(".js") || path.basename(f) === "changelog.js") continue;
  const before = fs.readFileSync(f, "utf8"); let s = before;
  const card = whole[rel.split(path.sep).join("/")];
  if (card) { let n = 0; s = s.replace(/^( *)\["[^"]*\bMIT\b[^"]*", "[^"]*[Ff]ork[^"]*"\],$/gm, (_, i) => (n++, `${i}[${card.map((t) => JSON.stringify(t)).join(", ")}],`)); if (n !== 1) throw new Error(`${rel}: ${n} license cards`); }
  s = s.replaceAll("https://opensource.org/licenses/MIT", "https://www.gnu.org/licenses/gpl-3.0.html").replaceAll("MIT-Lizenz", "GPL-v3-Lizenz").replace(/\bMIT\b/g, "GPL v3");
  if (s !== before) { fs.writeFileSync(f, s); changed++; }
}
const cl = path.join(lib, "changelog.js"); let c = fs.readFileSync(cl, "utf8"); const langs = ["en", "fr", "de", "it", "es", "pt", "zh", "hi"]; let i = 0;
c = c.replace(/^  latest: \[$/gm, (m) => `${m}\n${news[langs[i++]].map((e) => `    ${JSON.stringify(e)},`).join("\n")}`);
if (i !== 8) throw new Error(`changelog: ${i} latest blocks`);
fs.writeFileSync(cl, c); console.log(`${changed} files switched to GPL v3, changelog filled in ${i} languages`);
// v1.8.0: soften the PR #64 titles (the fix is not confirmed on a two-screen PC) and give "latest" its version.
const soft = [
  ["The first capture after a break covers both screens", "Ready for the first capture after a break"],
  ["La première capture après une pause couvre les deux écrans", "Prêt pour la première capture après une pause"],
  ["Die erste Aufnahme nach einer Pause deckt beide Bildschirme ab", "Bereit für die erste Aufnahme nach einer Pause"],
  ["La prima cattura dopo una pausa copre entrambi gli schermi", "Pronto per la prima cattura dopo una pausa"],
  ["La primera captura tras una pausa cubre ambas pantallas", "Listo para la primera captura tras una pausa"],
  ["A primeira captura depois de uma pausa cobre as duas telas", "Pronto para a primeira captura depois de uma pausa"],
  ["休息后的第一次截图覆盖两个屏幕", "为休息后的第一次截图做好准备"],
  ["ब्रेक के बाद पहला कैप्चर दोनों स्क्रीन पर", "ब्रेक के बाद पहले कैप्चर के लिए तैयार"],
];
const once = (from, to, want) => { const n = c.split(from).length - 1; if (n !== want) throw new Error(`${from}: ${n}, expected ${want}`); c = c.replaceAll(from, to); };
for (const [a, b] of soft) once(`"${a}"`, `"${b}"`, 1);
once('{ id: "latest", version: null, date: "2026-12-07" }', '{ id: "1.8.0", version: "1.8.0", date: "2026-12-28" }', 1);
once("\n  latest: [\n", '\n  "1.8.0": [\n', 8);
fs.writeFileSync(cl, c); console.log("v1.8.0 stamped");
