// The help's search box, and the copy buttons of the install lines. Both pages work without it.
for (const button of document.querySelectorAll("[data-copy]")) {
  button.hidden = !navigator.clipboard;
  button.addEventListener("click", async () => {
    await navigator.clipboard.writeText(document.getElementById(button.dataset.copy).textContent.trim());
    button.textContent = "Copied";
    setTimeout(() => (button.textContent = "Copy"), 1500);
  });
}

const box = document.getElementById("search");
if (box) {
  const list = document.getElementById("hits");
  let chosen = 0;

  const choose = (index) => {
    const links = list.querySelectorAll("a");
    if (!links.length) return;
    chosen = (index + links.length) % links.length;
    links.forEach((link, i) => link.classList.toggle("chosen", i === chosen));
    links[chosen].scrollIntoView({ block: "nearest" });
  };

  const show = () => {
    const words = box.value.trim().toLowerCase();
    list.replaceChildren();
    list.hidden = !words;
    if (!words) return;
    // Names that start with the words first, then names that hold them.
    const hits = (window.helpPages || [])
      .map((page) => ({ page, at: page[0].toLowerCase().indexOf(words) }))
      .filter((hit) => hit.at >= 0)
      .sort((a, b) => (a.at > 0) - (b.at > 0) || a.page[0].length - b.page[0].length)
      .slice(0, 12);
    for (const { page } of hits) {
      const link = document.createElement("a");
      link.href = box.dataset.root + page[1];
      const kind = document.createElement("small");
      kind.textContent = page[2];
      link.append(page[0], kind);
      const item = document.createElement("li");
      item.append(link);
      list.append(item);
    }
    if (!hits.length) {
      const none = document.createElement("li");
      none.className = "none";
      none.textContent = "No page has that in its name.";
      list.append(none);
    }
    choose(0);
  };

  box.addEventListener("input", show);
  box.addEventListener("focus", show);
  box.addEventListener("keydown", (event) => {
    if (event.key === "ArrowDown" || event.key === "ArrowUp") {
      event.preventDefault();
      choose(chosen + (event.key === "ArrowDown" ? 1 : -1));
    } else if (event.key === "Enter") {
      list.querySelector("a.chosen")?.click();
    } else if (event.key === "Escape") {
      list.hidden = true;
    }
  });
  document.addEventListener("click", (event) => {
    if (!event.target.closest(".search")) list.hidden = true;
  });
  document.addEventListener("keydown", (event) => {
    if (event.key === "/" && !event.target.closest("input")) {
      event.preventDefault();
      box.focus();
    }
  });
}
