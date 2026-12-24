export function initDragMoves(listElement, getMoves, onChange) {
    let draggedIndex = null;

    function render() {
        const moves = getMoves();
        listElement.innerHTML = "";

        moves.forEach((move, index) => {
            const li = document.createElement("li");
            li.className = "list-group-item d-flex justify-content-between align-items-center";
            li.draggable = true;
            li.dataset.index = String(index);
            li.style.cursor = "grab";

            const left = document.createElement("span");
            left.innerHTML = `<span class="text-muted me-2">⋮⋮</span><strong>#${index}</strong> ${escapeHtml(move)}`;

            const removeBtn = document.createElement("button");
            removeBtn.type = "button";
            removeBtn.className = "btn btn-sm btn-outline-danger";
            removeBtn.textContent = "x";
            removeBtn.disabled = moves.length <= 3;
            removeBtn.title = moves.length <= 3 ? "Минимум 3 хода" : "Удалить ход";
            removeBtn.addEventListener("click", () => {
                if (moves.length <= 3) return;
                const next = moves.filter((_, i) => i !== index);
                onChange(next, "remove", index);
            });

            li.addEventListener("dragstart", (e) => {
                draggedIndex = index;
                li.classList.add("active");
                if (e.dataTransfer) {
                    e.dataTransfer.effectAllowed = "move";
                    e.dataTransfer.setData("text/plain", String(index));
                }
            });

            li.addEventListener("dragend", () => {
                draggedIndex = null;
                li.classList.remove("active");
                listElement.querySelectorAll("li").forEach((el) => el.classList.remove("border-primary"));
            });

            li.addEventListener("dragover", (e) => {
                e.preventDefault();
                if (e.dataTransfer) {
                    e.dataTransfer.dropEffect = "move";
                }
                li.classList.add("border-primary");
            });

            li.addEventListener("dragleave", () => {
                li.classList.remove("border-primary");
            });

            li.addEventListener("drop", (e) => {
                e.preventDefault();
                li.classList.remove("border-primary");

                const fromIndex = draggedIndex ?? Number(e.dataTransfer?.getData("text/plain"));
                const toIndex = index;
                if (Number.isNaN(fromIndex) || fromIndex === toIndex) return;

                const next = [...moves];
                const [movedItem] = next.splice(fromIndex, 1);
                next.splice(toIndex, 0, movedItem);
                onChange(next, "reorder");
            });

            li.append(left, removeBtn);
            listElement.append(li);
        });
    }

    return { render };
}

function escapeHtml(text) {
    return String(text)
        .replace(/&/g, "&amp;")
        .replace(/</g, "&lt;")
        .replace(/>/g, "&gt;")
        .replace(/"/g, "&quot;");
}
