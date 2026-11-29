// Tala's chat box: sends the question to /Tala/Ask and shows the answer as a chat bubble.
// All styling is Bootstrap classes, no custom CSS.

const form = document.getElementById("ask-form");
const input = document.getElementById("question");
const chat = document.getElementById("chat");

// A handbook reference such as 7.8.2.3 or Appendix D2.
const sectionNumber = /^(\d+(\.\d+)*|Appendix [A-Z]\d*)$/;

// A link that opens that section on the Handbook page in a new tab, so the chat stays open.
function sectionLink(number) {
    const link = document.createElement("a");
    link.href = form.dataset.handbook + "#sec-" + number.replace(/ /g, "-");
    link.target = "_blank";
    link.rel = "noopener";
    link.className = "link-success fw-semibold";
    link.textContent = number;
    return link;
}

// Adds one line of Tala's answer, turning [7.8.2.3] (or [7.8.2.3, 7.8.2.4]) into links.
// Only text nodes and links are created (never innerHTML), so any HTML in the answer stays harmless.
function appendWithLinks(paragraph, line) {
    const brackets = /\[([^\]]+)\]/g;
    let last = 0;
    let match;
    while ((match = brackets.exec(line)) !== null) {
        paragraph.append(line.slice(last, match.index));
        const numbers = match[1].split(/,\s*/);
        if (numbers.every(n => sectionNumber.test(n))) {
            paragraph.append("[");
            numbers.forEach((n, i) => paragraph.append(...(i > 0 ? [", ", sectionLink(n)] : [sectionLink(n)])));
            paragraph.append("]");
        } else {
            paragraph.append(match[0]);
        }
        last = brackets.lastIndex;
    }
    paragraph.append(line.slice(last));
}

// Puts text in a bubble, one paragraph per line. Section links only in Tala's bubbles.
function setText(bubble, text, withLinks) {
    bubble.replaceChildren();
    for (const line of text.split("\n")) {
        const paragraph = document.createElement("p");
        paragraph.className = "mb-1";
        if (line === "") paragraph.textContent = " "; // a non-breaking space keeps blank lines visible
        else if (withLinks) appendWithLinks(paragraph, line);
        else paragraph.textContent = line;
        bubble.appendChild(paragraph);
    }
}

function addMessage(who, text) {
    // First message: hide the greeting and push the question box to the bottom of the screen.
    document.getElementById("hello").classList.add("d-none");
    document.getElementById("tala").classList.add("min-vh-100");

    const bubble = document.createElement("div");
    bubble.className = who === "user"
        ? "align-self-end bg-success text-white rounded-3 px-3 py-2"
        : "align-self-start bg-white border rounded-3 px-3 py-2";
    setText(bubble, text, who !== "user");

    chat.appendChild(bubble);
    bubble.scrollIntoView({ behavior: "smooth", block: "end" });
    return bubble;
}

form.addEventListener("submit", async (event) => {
    event.preventDefault();

    const question = input.value.trim();
    if (question === "") return;

    addMessage("user", question);
    input.value = "";
    const bubble = addMessage("tala", "Thinking...");

    try {
        // The anti-forgery token proves this request came from our own page.
        const token = form.querySelector("input[name='__RequestVerificationToken']").value;

        const response = await fetch(form.dataset.url, {
            method: "POST",
            headers: {
                "Content-Type": "application/json",
                "RequestVerificationToken": token
            },
            body: JSON.stringify({ question: question })
        });
        if (response.status === 429) {
            setText(bubble, "That's a lot of questions at once. Wait a minute, then ask again.", false);
            return;
        }
        if (!response.ok) throw new Error("Bad response: " + response.status);

        const data = await response.json();
        setText(bubble, data.answer, true);

        // Show which handbook sections the answer came from, each one clickable.
        if (data.sources && data.sources.length > 0) {
            const small = document.createElement("small");
            small.className = "d-block text-muted mt-2";
            small.append("Sources: ");
            data.sources.forEach((source, i) => {
                if (i > 0) small.append(" | ");
                const [number, ...title] = source.split(" - ");
                small.append(sectionLink(number), title.length ? " - " + title.join(" - ") : "");
            });
            bubble.appendChild(small);
        }
    } catch (error) {
        setText(bubble, "Tala couldn't answer just now. Check your connection and send the question again.", false);
    }
});
