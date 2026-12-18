
document.addEventListener("DOMContentLoaded", function () {
    const assistant = document.getElementById("aiAssistant");

    if (!assistant) return;

    const toggleButton = document.getElementById("aiAssistantToggle");
    const closeButton = document.getElementById("aiAssistantClose");
    const panel = document.getElementById("aiAssistantPanel");
    const messages = document.getElementById("aiAssistantMessages");
    const form = document.getElementById("aiAssistantForm");
    const input = document.getElementById("aiAssistantInput");
    const sendButton = document.getElementById("aiAssistantSend");
    let sending = false;

    function openAssistant() {
        panel.hidden = false;
        toggleButton.setAttribute("aria-expanded", "true");
        input.focus();
    }

    function closeAssistant() {
        panel.hidden = true;
        toggleButton.setAttribute("aria-expanded", "false");
        toggleButton.focus();
    }

    toggleButton.addEventListener("click", function () {
        if (panel.hidden) {
            openAssistant();
        } else {
            closeAssistant();
        }
    });

    closeButton.addEventListener("click", closeAssistant);

    document.addEventListener("keydown", function (event) {
        if (event.key === "Escape" && !panel.hidden) {
            closeAssistant();
        }
    });

    // Text is written with textContent only, so a question or a reply is never parsed as HTML.
    // type: "user", "reply", "pending" or "error".
    function addMessage(type, text) {
        const bubble = document.createElement("div");
        bubble.className = "ai-assistant__message ai-assistant__message--" + type;
        bubble.dir = "auto";
        bubble.textContent = text;
        messages.appendChild(bubble);
        messages.scrollTop = messages.scrollHeight;
        return bubble;
    }

    // The endpoint sends { error } in the interface language. Other failures (403, antiforgery 400) have no body.
    function errorText(response, data) {
        if (data && typeof data.error === "string") return data.error;
        if (response.status === 403) {
            return uiText("You do not have permission to use the assistant.", "ليس لديك صلاحية لاستخدام المساعد.");
        }
        if (response.status === 400) {
            return uiText("The request was rejected. Please reload the page and try again.",
                "رُفض الطلب. يرجى إعادة تحميل الصفحة ثم المحاولة مرة أخرى.");
        }
        return uiText("The assistant could not answer. Please try again.",
            "تعذّرت الإجابة. يرجى المحاولة مرة أخرى.");
    }

    async function sendQuestion(question) {
        const formData = new FormData();
        formData.append("message", question);

        // postForm, uiText and handleSessionExpired come from site.js; postForm adds the antiforgery header.
        const response = await postForm(assistant.dataset.askUrl, formData);
        if (response.status === 401) {
            await handleSessionExpired(uiText("Your session has expired. Please log in again.",
                "انتهت الجلسة، يرجى تسجيل الدخول مرة أخرى."));
            return;
        }

        let data = null;
        try { data = await response.json(); } catch (e) { }

        if (!response.ok || !data || typeof data.reply !== "string") {
            addMessage("error", errorText(response, data));
            return;
        }
        addMessage("reply", data.reply);
        if (data.truncated) {
            addMessage("error", uiText("The answer was cut off because it was too long.",
                "لم تكتمل الإجابة لأنها طويلة."));
        }
    }

    form.addEventListener("submit", async function (event) {
        event.preventDefault();
        const question = input.value.trim();
        if (sending || !question) return;

        sending = true;
        sendButton.disabled = true;
        addMessage("user", question);
        input.value = "";
        const pending = addMessage("pending", uiText("Preparing the answer…", "جارٍ إعداد الإجابة…"));

        try {
            await sendQuestion(question);
        } catch (e) {
            addMessage("error", uiText("Connection failed. Check your network and try again.",
                "تعذر الاتصال. تحقق من الشبكة وحاول مرة أخرى."));
        } finally {
            pending.remove();
            sending = false;
            sendButton.disabled = false;
            if (!panel.hidden) input.focus();
        }
    });

    // Disabled in the HTML, so the form cannot be submitted as a normal page request without this script.
    input.disabled = false;
    sendButton.disabled = false;
});
