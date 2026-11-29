// Tala's chat box: sends the question to /Tala/Ask and shows the answer as a chat bubble.
// All styling is Bootstrap classes, no custom CSS.

const form = document.getElementById("ask-form");
const input = document.getElementById("question");
const chat = document.getElementById("chat");
const sendButton = form.querySelector("button[type='submit']");

// ---------- Photo ----------
// The photo lives only in this variable (as JPEG text) until it is sent. It is never put in the page address,
// browser storage or the chat history.
const photoInput = document.getElementById("photo-input");
const photoPreview = document.getElementById("photo-preview");
const photoThumb = document.getElementById("photo-thumb");
const photoError = document.getElementById("photo-error");
let photo = null; // base64 JPEG text, or null

const MAX_SIDE = 1280;

function showPhotoError(message) {
    photoError.textContent = message;
    photoError.classList.toggle("d-none", message === "");
}

function clearPhoto() {
    photo = null;
    photoInput.value = "";
    photoThumb.removeAttribute("src");
    photoPreview.classList.add("d-none");
}

// Redraws the picture smaller as JPEG. That keeps the upload small, and drawing on a canvas also drops hidden data
// such as the GPS location stored inside phone photos.
function shrinkToJpeg(file) {
    return new Promise((resolve, reject) => {
        const reader = new FileReader();
        reader.onerror = () => reject(new Error("read"));
        reader.onload = () => {
            const image = new Image();
            image.onerror = () => reject(new Error("decode"));
            image.onload = () => {
                const scale = Math.min(1, MAX_SIDE / Math.max(image.width, image.height));
                const canvas = document.createElement("canvas");
                canvas.width = Math.max(1, Math.round(image.width * scale));
                canvas.height = Math.max(1, Math.round(image.height * scale));
                const context = canvas.getContext("2d");
                context.fillStyle = "#ffffff"; // PNGs with see-through areas would turn black otherwise
                context.fillRect(0, 0, canvas.width, canvas.height);
                context.drawImage(image, 0, 0, canvas.width, canvas.height);
                resolve(canvas.toDataURL("image/jpeg", 0.8)); // a data: address, which the page's security policy allows
            };
            image.src = reader.result;
        };
        reader.readAsDataURL(file);
    });
}

document.getElementById("photo-button").addEventListener("click", () => photoInput.click());
document.getElementById("photo-remove").addEventListener("click", () => { clearPhoto(); showPhotoError(""); });

photoInput.addEventListener("change", async () => {
    const file = photoInput.files[0];
    if (!file) return;
    showPhotoError("");

    try {
        const dataUrl = await shrinkToJpeg(file);
        photo = dataUrl.split(",")[1];
        photoThumb.src = dataUrl;
        photoPreview.classList.remove("d-none");
    } catch (error) {
        clearPhoto();
        showPhotoError("That picture could not be opened. Try a JPG, PNG or WebP photo.");
    }
});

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
    const sendingPhoto = photo !== null;
    if (question === "" && !sendingPhoto) return;

    addMessage("user", sendingPhoto ? (question === "" ? "[Photo attached]" : question + "\n[Photo attached]") : question);
    input.value = "";
    const imageBase64 = photo;
    clearPhoto();
    showPhotoError("");
    const bubble = addMessage("tala", "Thinking...");
    sendButton.disabled = true; // stops a double click from sending the same photo twice

    try {
        // The anti-forgery token proves this request came from our own page.
        const token = form.querySelector("input[name='__RequestVerificationToken']").value;

        const response = await fetch(sendingPhoto ? form.dataset.imageUrl : form.dataset.url, {
            method: "POST",
            headers: {
                "Content-Type": "application/json",
                "RequestVerificationToken": token
            },
            body: JSON.stringify(sendingPhoto ? { question: question, imageBase64: imageBase64 } : { question: question })
        });
        if (response.status === 429) {
            setText(bubble, "That's a lot of questions at once. Wait a minute, then ask again.", false);
            return;
        }
        if (response.status === 400 && sendingPhoto) {
            const problem = await response.json().catch(() => null);
            setText(bubble, (problem && problem.error) || "That picture could not be used. Try another one.", false);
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
    } finally {
        sendButton.disabled = false;
    }
});
