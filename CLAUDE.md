import tkinter as tk
from tkinter import ttk, messagebox, filedialog
from pathlib import Path
import sys

from PIL import Image, ImageTk, ImageGrab
import chess


# ============================================================
# ШЛЯХИ ДО FENIFY
# ============================================================

BASE = Path(__file__).resolve().parent
FENIFY_DIR = BASE / "fenify-main"
FENIFY_SRC = FENIFY_DIR / "src"

sys.path.insert(0, str(FENIFY_SRC))

try:
    from board_predictor import BoardPredictor
except Exception as error:
    BoardPredictor = None
    IMPORT_ERROR = error
else:
    IMPORT_ERROR = None


# ============================================================
# ГЛОБАЛЬНІ ЗМІННІ
# ============================================================

current_image = None
current_photo = None
current_file = None
clipboard_counter = 0

image_files = []
current_index = -1

predictor = None

board = chess.Board()
board.clear()

board_flipped = False

SQUARE_SIZE = 50
BOARD_SIZE = SQUARE_SIZE * 8


# ============================================================
# ПОШУК МОДЕЛІ
# ============================================================

def find_model():
    models = list(FENIFY_DIR.glob("*cpu.pt"))

    if not models:
        raise FileNotFoundError(
            "Не знайдено CPU-модель Fenify (*.pt).\n\n"
            f"Перевірте папку:\n{FENIFY_DIR}"
        )

    return models[0]


# ============================================================
# ЗАВАНТАЖЕННЯ МОДЕЛІ
# ============================================================

def load_predictor():
    global predictor

    if predictor is not None:
        return predictor

    if BoardPredictor is None:
        raise RuntimeError(
            "Не вдалося підключити Fenify.\n\n"
            f"{IMPORT_ERROR}"
        )

    model_path = find_model()

    status.config(text="Завантажую модель Fenify...")
    root.config(cursor="wait")
    root.update()

    predictor = BoardPredictor(str(model_path))

    root.config(cursor="")

    return predictor


# ============================================================
# ПОШУК УСІХ ЗОБРАЖЕНЬ У ПАПЦІ
# ============================================================

def scan_image_folder(file_path):
    global image_files, current_index

    folder = Path(file_path).parent

    extensions = {
        ".png",
        ".jpg",
        ".jpeg",
        ".bmp",
        ".webp",
        ".gif"
    }

    image_files = sorted([
        p for p in folder.iterdir()
        if p.is_file() and p.suffix.lower() in extensions
    ])

    selected = Path(file_path)

    try:
        current_index = image_files.index(selected)
    except ValueError:
        current_index = -1

    update_counter()


# ============================================================
# ВІДКРИТТЯ ФАЙЛУ
# ============================================================

def load_image_file(file_path):
    global current_image
    global current_photo
    global current_file

    try:
        current_file = Path(file_path)

        current_image = Image.open(
            current_file
        ).convert("RGB")

        preview = current_image.copy()
        preview.thumbnail((390, 390))

        current_photo = ImageTk.PhotoImage(
            preview
        )

        image_label.config(
            image=current_photo,
            text=""
        )

        image_path_label.config(
            text=str(current_file)
        )

        status.config(
            text="Зображення відкрито ✓"
        )

    except Exception as error:
        messagebox.showerror(
            "Помилка",
            f"Не вдалося відкрити зображення.\n\n{error}"
        )


# ============================================================
# ВІДКРИТИ ЗОБРАЖЕННЯ
# ============================================================

def open_image():
    file_path = filedialog.askopenfilename(
        title="Відкрити шахову діаграму",
        filetypes=[
            ("Зображення", "*.png *.jpg *.jpeg *.bmp *.webp *.gif"),
            ("Усі файли", "*.*")
        ]
    )

    if not file_path:
        return

    scan_image_folder(file_path)
    load_image_file(file_path)


# ============================================================
# ВСТАВЛЕННЯ З БУФЕРА ОБМІНУ
# ============================================================

def paste_from_clipboard(event=None):
    global current_image
    global current_photo
    global current_file
    global clipboard_counter
    global image_files
    global current_index

    try:
        clipboard_data = ImageGrab.grabclipboard()

        # Якщо в буфері лежить безпосередньо зображення
        if isinstance(clipboard_data, Image.Image):
            img = clipboard_data.convert("RGB")

        # Іноді Windows повертає список шляхів до скопійованих файлів
        elif isinstance(clipboard_data, list) and clipboard_data:
            first_path = Path(clipboard_data[0])

            if not first_path.exists():
                raise ValueError("Файл із буфера обміну не знайдено.")

            img = Image.open(first_path).convert("RGB")

        else:
            messagebox.showwarning(
                "У буфері немає зображення",
                "Скопіюйте шахову діаграму як зображення, "
                "а потім натисніть Ctrl+V або кнопку "
                "«Вставити з буфера»."
            )
            return "break"

        clipboard_counter += 1

        current_image = img
        current_file = None

        # Для картинки з буфера немає папки з набором файлів
        image_files = []
        current_index = -1
        update_counter()

        preview = current_image.copy()
        preview.thumbnail((390, 390))

        current_photo = ImageTk.PhotoImage(preview)

        image_label.config(
            image=current_photo,
            text=""
        )

        image_path_label.config(
            text=f"Буфер обміну #{clipboard_counter}"
        )

        status.config(
            text="Зображення вставлено з буфера. Розпізнаю..."
        )

        root.update()

        # Головна функція v4:
        # після Ctrl+V одразу запускаємо Fenify
        recognize_image()

    except Exception as error:
        messagebox.showerror(
            "Помилка буфера обміну",
            f"Не вдалося отримати зображення з буфера.\n\n{error}"
        )

        status.config(
            text="Помилка вставлення з буфера"
        )

    return "break"


# ============================================================
# ПОПЕРЕДНЄ / НАСТУПНЕ
# ============================================================

def previous_image():
    global current_index

    if not image_files:
        return

    if current_index <= 0:
        current_index = len(image_files) - 1
    else:
        current_index -= 1

    load_image_file(
        image_files[current_index]
    )

    update_counter()


def next_image():
    global current_index

    if not image_files:
        return

    if current_index >= len(image_files) - 1:
        current_index = 0
    else:
        current_index += 1

    load_image_file(
        image_files[current_index]
    )

    update_counter()


def update_counter():
    if image_files and current_index >= 0:
        counter_label.config(
            text=f"{current_index + 1} / {len(image_files)}"
        )
    else:
        counter_label.config(
            text="0 / 0"
        )


# ============================================================
# РОЗПІЗНАВАННЯ
# ============================================================

def recognize_image():
    global board

    if current_image is None:
        messagebox.showwarning(
            "Немає зображення",
            "Спочатку відкрийте зображення."
        )
        return

    try:
        model = load_predictor()

        status.config(
            text="Розпізнаю шахову позицію..."
        )

        root.config(cursor="wait")
        root.update()

        prediction = model.predict(
            current_image
        )

        board = prediction.board

        board.turn = (
            chess.WHITE
            if turn_var.get() == "white"
            else chess.BLACK
        )

        board.castling_rights = chess.BB_EMPTY
        board.ep_square = None
        board.halfmove_clock = 0
        board.fullmove_number = 1

        update_all()

        root.config(cursor="")

        if auto_copy_var.get():
            auto_copy_fen(show_status=True)
        else:
            status.config(
                text="Діаграму розпізнано ✓"
            )

    except Exception as error:
        root.config(cursor="")

        messagebox.showerror(
            "Помилка розпізнавання",
            str(error)
        )

        status.config(
            text="Помилка розпізнавання"
        )


# ============================================================
# ОНОВЛЕННЯ
# ============================================================

def update_all():
    update_fen()
    update_ascii()
    draw_board()


def update_fen():
    fen_entry.delete(0, tk.END)
    fen_entry.insert(0, board.fen())


def update_ascii():
    ascii_text.delete(
        "1.0",
        tk.END
    )

    ascii_text.insert(
        tk.END,
        str(board)
    )


# ============================================================
# АВТОКОПІЮВАННЯ FEN
# ============================================================

def auto_copy_fen(show_status=True):
    """
    Копіює поточний FEN у буфер обміну, якщо увімкнено
    «Автокопіювати FEN».
    """
    if not auto_copy_var.get():
        return

    fen = fen_entry.get().strip()

    if not fen:
        return

    root.clipboard_clear()
    root.clipboard_append(fen)
    root.update_idletasks()

    if show_status:
        status.config(
            text="FEN автоматично скопійовано — можна вставляти в ChessBase ✓"
        )


# ============================================================
# ХІД
# ============================================================

def change_turn():
    board.turn = (
        chess.WHITE
        if turn_var.get() == "white"
        else chess.BLACK
    )

    update_fen()

    if auto_copy_var.get():
        auto_copy_fen(show_status=True)
    else:
        status.config(
            text="Чергу ходу змінено ✓"
        )


# ============================================================
# FEN → ДОШКА
# ============================================================

def load_fen_from_entry():
    global board

    fen = fen_entry.get().strip()

    try:
        board = chess.Board(fen)

        turn_var.set(
            "white"
            if board.turn == chess.WHITE
            else "black"
        )

        update_ascii()
        draw_board()

        if auto_copy_var.get():
            auto_copy_fen(show_status=True)
        else:
            status.config(
                text="FEN завантажено ✓"
            )

    except ValueError:
        messagebox.showerror(
            "Помилка",
            "Некоректний FEN."
        )


# ============================================================
# ПОВОРОТ ДОШКИ
# ============================================================

def flip_board():
    global board_flipped

    board_flipped = not board_flipped

    draw_board()

    status.config(
        text="Дошку повернуто ✓"
    )


# ============================================================
# МАЛЮВАННЯ ДОШКИ
# ============================================================

UNICODE_PIECES = {
    "K": "♔",
    "Q": "♕",
    "R": "♖",
    "B": "♗",
    "N": "♘",
    "P": "♙",
    "k": "♚",
    "q": "♛",
    "r": "♜",
    "b": "♝",
    "n": "♞",
    "p": "♟"
}


def display_to_square(row, col):
    if not board_flipped:
        rank = 7 - row
        file = col
    else:
        rank = row
        file = 7 - col

    return chess.square(
        file,
        rank
    )


def draw_board():
    board_canvas.delete("all")

    for row in range(8):
        for col in range(8):

            x1 = col * SQUARE_SIZE
            y1 = row * SQUARE_SIZE

            x2 = x1 + SQUARE_SIZE
            y2 = y1 + SQUARE_SIZE

            if (row + col) % 2 == 0:
                square_color = "#F0D9B5"
            else:
                square_color = "#B58863"

            board_canvas.create_rectangle(
                x1,
                y1,
                x2,
                y2,
                fill=square_color,
                outline=square_color
            )

            square = display_to_square(
                row,
                col
            )

            piece = board.piece_at(
                square
            )

            if piece:
                symbol = UNICODE_PIECES[
                    piece.symbol()
                ]

                board_canvas.create_text(
                    x1 + SQUARE_SIZE / 2,
                    y1 + SQUARE_SIZE / 2,
                    text=symbol,
                    font=("Segoe UI Symbol", 35)
                )

    # Координати
    for col in range(8):
        if board_flipped:
            file_letter = chr(
                ord("h") - col
            )
        else:
            file_letter = chr(
                ord("a") + col
            )

        board_canvas.create_text(
            col * SQUARE_SIZE + SQUARE_SIZE - 7,
            BOARD_SIZE - 8,
            text=file_letter,
            font=("Arial", 8, "bold")
        )

    for row in range(8):
        if board_flipped:
            rank_number = row + 1
        else:
            rank_number = 8 - row

        board_canvas.create_text(
            7,
            row * SQUARE_SIZE + 9,
            text=str(rank_number),
            font=("Arial", 8, "bold")
        )


# ============================================================
# КЛАЦАННЯ ПО ДОШЦІ
# ============================================================

def board_click(event):
    col = event.x // SQUARE_SIZE
    row = event.y // SQUARE_SIZE

    if not (
        0 <= col <= 7
        and 0 <= row <= 7
    ):
        return

    square = display_to_square(
        row,
        col
    )

    open_piece_editor(
        square
    )


# ============================================================
# РЕДАКТОР ФІГУРИ
# ============================================================

def open_piece_editor(square):
    editor = tk.Toplevel(root)

    editor.title(
        f"Клітинка {chess.square_name(square)}"
    )

    editor.resizable(
        False,
        False
    )

    ttk.Label(
        editor,
        text=f"Що стоїть на {chess.square_name(square)}?",
        font=("Arial", 12, "bold")
    ).pack(
        padx=20,
        pady=12
    )

    pieces_frame = ttk.Frame(
        editor
    )

    pieces_frame.pack(
        padx=15,
        pady=5
    )

    choices = [
        ("♔", chess.Piece(chess.KING, chess.WHITE)),
        ("♕", chess.Piece(chess.QUEEN, chess.WHITE)),
        ("♖", chess.Piece(chess.ROOK, chess.WHITE)),
        ("♗", chess.Piece(chess.BISHOP, chess.WHITE)),
        ("♘", chess.Piece(chess.KNIGHT, chess.WHITE)),
        ("♙", chess.Piece(chess.PAWN, chess.WHITE)),

        ("♚", chess.Piece(chess.KING, chess.BLACK)),
        ("♛", chess.Piece(chess.QUEEN, chess.BLACK)),
        ("♜", chess.Piece(chess.ROOK, chess.BLACK)),
        ("♝", chess.Piece(chess.BISHOP, chess.BLACK)),
        ("♞", chess.Piece(chess.KNIGHT, chess.BLACK)),
        ("♟", chess.Piece(chess.PAWN, chess.BLACK))
    ]

    def choose_piece(piece):
        if piece is None:
            board.remove_piece_at(
                square
            )
        else:
            board.set_piece_at(
                square,
                piece
            )

        update_all()

        if auto_copy_var.get():
            auto_copy_fen(show_status=True)
        else:
            status.config(
                text=f"{chess.square_name(square)} змінено ✓"
            )

        editor.destroy()

    for index, (symbol, piece) in enumerate(choices):
        row = index // 6
        col = index % 6

        tk.Button(
            pieces_frame,
            text=symbol,
            font=("Segoe UI Symbol", 23),
            width=2,
            command=lambda p=piece: choose_piece(p)
        ).grid(
            row=row,
            column=col,
            padx=3,
            pady=3
        )

    ttk.Button(
        editor,
        text="Очистити клітинку",
        command=lambda: choose_piece(None)
    ).pack(
        pady=12
    )


# ============================================================
# ЛІЧИЛЬНИК ЗБЕРЕЖЕНИХ ПОЗИЦІЙ
# ============================================================

def get_saved_count():
    results_path = BASE / "results.txt"

    if not results_path.exists():
        return 0

    try:
        with open(results_path, "r", encoding="utf-8") as file:
            return sum(1 for line in file if line.strip())
    except Exception:
        return 0


def update_saved_counter():
    count = get_saved_count()

    try:
        saved_counter_label.config(
            text=f"Оброблено: {count}"
        )
    except Exception:
        pass


def make_result_line(source_name, fen):
    """
    Один запис = один фізичний рядок.
    Забираємо можливі переноси рядків із назви та FEN.
    """
    safe_source = str(source_name).replace("\r", " ").replace("\n", " ").strip()
    safe_fen = str(fen).replace("\r", " ").replace("\n", " ").strip()

    return f"{safe_source} | {safe_fen}\n"


# ============================================================
# ЗБЕРЕЖЕННЯ РЕЗУЛЬТАТУ
# ============================================================

def save_result():
    if current_image is None:
        messagebox.showwarning(
            "Немає зображення",
            "Спочатку відкрийте або вставте зображення."
        )
        return

    fen = fen_entry.get().strip()

    if not fen:
        messagebox.showwarning(
            "Немає FEN",
            "Спочатку розпізнайте позицію."
        )
        return

    results_path = BASE / "results.txt"

    if current_file is not None:
        source_name = current_file.name
    else:
        source_name = f"clipboard_{clipboard_counter:04d}"

    with open(
        results_path,
        "a",
        encoding="utf-8",
        newline="\n"
    ) as file:
        file.write(
            make_result_line(source_name, fen)
        )

    update_saved_counter()

    status.config(
        text=f"Збережено: {source_name} ✓"
    )


def save_and_next():
    """
    Зберігає поточний FEN одним рядком.
    Для списку файлів переходить до наступної діаграми.
    Для Ctrl+V чекає наступне зображення з буфера.
    """
    global current_index

    fen = fen_entry.get().strip()

    if not fen:
        messagebox.showwarning(
            "Немає FEN",
            "Спочатку розпізнайте або введіть позицію."
        )
        return

    if current_file is not None:
        source_name = current_file.name
    else:
        source_name = f"clipboard_{clipboard_counter:04d}"

    results_path = BASE / "results.txt"

    with open(
        results_path,
        "a",
        encoding="utf-8",
        newline="\n"
    ) as file:
        file.write(
            make_result_line(source_name, fen)
        )

    update_saved_counter()

    # Якщо працюємо з файлами у папці — переходимо вперед.
    if image_files and 0 <= current_index < len(image_files):
        if current_index < len(image_files) - 1:
            current_index += 1
            load_image_file(image_files[current_index])
            update_counter()
            root.after(120, recognize_image)
        else:
            status.config(
                text="Позицію збережено ✓ Це останнє зображення у папці."
            )
    else:
        # Для Ctrl+V наступне зображення з'явиться після нового копіювання.
        status.config(
            text="Позицію збережено ✓ Скопіюйте наступну діаграму і натисніть Ctrl+V."
        )


def copy_fen():
    text = fen_entry.get().strip()

    root.clipboard_clear()
    root.clipboard_append(text)

    status.config(
        text="FEN скопійовано — можна вставляти в ChessBase ✓"
    )


def copy_ascii():
    text = ascii_text.get(
        "1.0",
        tk.END
    ).strip()

    root.clipboard_clear()
    root.clipboard_append(text)

    status.config(
        text="ASCII скопійовано ✓"
    )


# ============================================================
# ОЧИСТИТИ ДОШКУ
# ============================================================

def clear_board():
    global board

    board = chess.Board()
    board.clear()

    board.turn = (
        chess.WHITE
        if turn_var.get() == "white"
        else chess.BLACK
    )

    update_all()

    status.config(
        text="Дошку очищено ✓"
    )


# ============================================================
# ГОЛОВНЕ ВІКНО
# ============================================================

root = tk.Tk()

root.title(
    "Chess Diagram Reader v6"
)

root.geometry(
    "1120x880"
)


title = ttk.Label(
    root,
    text="Chess Diagram Reader v6",
    font=("Arial", 20, "bold")
)

title.pack(
    pady=(10, 2)
)


subtitle = ttk.Label(
    root,
    text="Ctrl+V → Fenify → FEN → перевірка → ChessBase"
)

subtitle.pack(
    pady=(0, 8)
)


# ============================================================
# ВЕРХНІ КНОПКИ
# ============================================================

top_buttons = ttk.Frame(root)

top_buttons.pack(
    pady=5
)


ttk.Button(
    top_buttons,
    text="Відкрити зображення",
    command=open_image
).pack(
    side="left",
    padx=4
)


ttk.Button(
    top_buttons,
    text="Вставити з буфера",
    command=paste_from_clipboard
).pack(
    side="left",
    padx=4
)


ttk.Button(
    top_buttons,
    text="← Попереднє",
    command=previous_image
).pack(
    side="left",
    padx=4
)


counter_label = ttk.Label(
    top_buttons,
    text="0 / 0"
)

counter_label.pack(
    side="left",
    padx=8
)


saved_counter_label = ttk.Label(
    top_buttons,
    text="Оброблено: 0"
)

saved_counter_label.pack(
    side="left",
    padx=8
)


ttk.Button(
    top_buttons,
    text="Наступне →",
    command=next_image
).pack(
    side="left",
    padx=4
)


ttk.Button(
    top_buttons,
    text="Розпізнати діаграму",
    command=recognize_image
).pack(
    side="left",
    padx=8
)


# ============================================================
# ОСНОВНА ОБЛАСТЬ
# ============================================================

main_frame = ttk.Frame(root)

main_frame.pack(
    fill="both",
    expand=True,
    padx=15,
    pady=5
)


left_frame = ttk.Frame(
    main_frame
)

left_frame.pack(
    side="left",
    fill="both",
    expand=True,
    padx=(0, 10)
)


right_frame = ttk.Frame(
    main_frame
)

right_frame.pack(
    side="right",
    fill="y"
)


# ============================================================
# ОРИГІНАЛ
# ============================================================

ttk.Label(
    left_frame,
    text="Оригінальна діаграма:",
    font=("Arial", 11, "bold")
).pack(
    anchor="w"
)


image_label = ttk.Label(
    left_frame,
    text="Зображення ще не вибрано",
    anchor="center"
)

image_label.pack(
    pady=5
)


image_path_label = ttk.Label(
    left_frame,
    text="",
    wraplength=500
)

image_path_label.pack(
    pady=3
)


# ============================================================
# РЕДАКТОР ДОШКИ
# ============================================================

ttk.Label(
    right_frame,
    text="Розпізнана позиція:",
    font=("Arial", 11, "bold")
).pack(
    anchor="w",
    pady=(0, 5)
)


board_canvas = tk.Canvas(
    right_frame,
    width=BOARD_SIZE,
    height=BOARD_SIZE,
    highlightthickness=1,
    highlightbackground="black"
)

board_canvas.pack()

board_canvas.bind(
    "<Button-1>",
    board_click
)


ttk.Label(
    right_frame,
    text="Клацніть по клітинці, щоб змінити фігуру."
).pack(
    pady=5
)


board_buttons = ttk.Frame(
    right_frame
)

board_buttons.pack(
    pady=3
)


ttk.Button(
    board_buttons,
    text="Повернути дошку",
    command=flip_board
).pack(
    side="left",
    padx=4
)


ttk.Button(
    board_buttons,
    text="Очистити дошку",
    command=clear_board
).pack(
    side="left",
    padx=4
)


# ============================================================
# ХІД
# ============================================================

turn_frame = ttk.LabelFrame(
    root,
    text="Хід"
)

turn_frame.pack(
    pady=7
)


turn_var = tk.StringVar(
    value="white"
)


ttk.Radiobutton(
    turn_frame,
    text="Білих",
    variable=turn_var,
    value="white",
    command=change_turn
).pack(
    side="left",
    padx=15,
    pady=5
)


ttk.Radiobutton(
    turn_frame,
    text="Чорних",
    variable=turn_var,
    value="black",
    command=change_turn
).pack(
    side="left",
    padx=15,
    pady=5
)


# ============================================================
# АВТОКОПІЮВАННЯ FEN
# ============================================================

auto_copy_var = tk.BooleanVar(value=True)

auto_copy_check = ttk.Checkbutton(
    root,
    text="Автокопіювати FEN після розпізнавання та виправлень",
    variable=auto_copy_var
)

auto_copy_check.pack(
    pady=(0, 5)
)


# ============================================================
# FEN
# ============================================================

fen_frame = ttk.Frame(root)

fen_frame.pack(
    fill="x",
    padx=20,
    pady=5
)


ttk.Label(
    fen_frame,
    text="FEN:",
    font=("Arial", 11, "bold")
).pack(
    anchor="w"
)


fen_entry = ttk.Entry(
    fen_frame,
    font=("Consolas", 11)
)

fen_entry.pack(
    fill="x",
    pady=4
)


fen_buttons = ttk.Frame(
    fen_frame
)

fen_buttons.pack()


ttk.Button(
    fen_buttons,
    text="Завантажити FEN",
    command=load_fen_from_entry
).pack(
    side="left",
    padx=5
)


ttk.Button(
    fen_buttons,
    text="Копіювати FEN",
    command=copy_fen
).pack(
    side="left",
    padx=5
)


ttk.Button(
    fen_buttons,
    text="Зберегти результат",
    command=save_result
).pack(
    side="left",
    padx=5
)




save_next_button = ttk.Button(
    root,
    text="Зберегти й наступна →",
    command=save_and_next
)
save_next_button.pack(pady=(0, 6))
# ============================================================
# ASCII
# ============================================================

ascii_frame = ttk.Frame(root)

ascii_frame.pack(
    fill="x",
    padx=20,
    pady=5
)


ttk.Label(
    ascii_frame,
    text="ASCII:",
    font=("Arial", 11, "bold")
).pack(
    anchor="w"
)


ascii_text = tk.Text(
    ascii_frame,
    height=8,
    font=("Consolas", 12),
    wrap="none"
)

ascii_text.pack(
    fill="x",
    pady=3
)


ttk.Button(
    ascii_frame,
    text="Копіювати ASCII",
    command=copy_ascii
).pack(
    pady=3
)


# ============================================================
# СТАТУС
# ============================================================

status = ttk.Label(
    root,
    text="Готово"
)

status.pack(
    pady=8
)


# ============================================================
# ГАРЯЧА КЛАВІША CTRL+V — НЕЗАЛЕЖНО ВІД РОЗКЛАДКИ
# ============================================================

def ctrl_key_handler(event):
    """
    Windows-код клавіші V = 86.
    Перевіряємо фізичну клавішу, а не keysym,
    тому Ctrl+V працює навіть при українській/російській розкладці.
    """
    try:
        if event.keycode == 86:
            return paste_from_clipboard(event)
    except Exception:
        pass


def bind_ctrl_handler_to_all_widgets(widget):
    try:
        widget.bind("<Control-KeyPress>", ctrl_key_handler, add="+")
    except tk.TclError:
        pass

    for child in widget.winfo_children():
        bind_ctrl_handler_to_all_widgets(child)


# Загальна прив'язка + прив'язка до кожного віджета.
root.bind_all("<Control-KeyPress>", ctrl_key_handler, add="+")
bind_ctrl_handler_to_all_widgets(root)

update_all()
update_saved_counter()

root.mainloop()



CHESS DIAGRAM READER 1.0
========================

Версія: 1.0
Дата завершення: 14.08.2026

ПРИЗНАЧЕННЯ
-----------
Chess Diagram Reader — програма для розпізнавання шахових
діаграм із зображень та буфера обміну.

Програма визначає розташування фігур і створює позицію
у форматі FEN для подальшого використання, зокрема в ChessBase.

МОЖЛИВОСТІ
-----------
- відкриття шахової діаграми із файлу;
- вставлення діаграми через Ctrl+V;
- автоматичне розпізнавання позиції;
- створення FEN;
- автоматичне копіювання FEN у буфер обміну;
- ручне виправлення розпізнаної позиції;
- вибір черги ходу: білі або чорні;
- поворот шахівниці;
- відображення позиції у форматі ASCII;
- збереження розпізнаних позицій у results.txt;
- обробка кількох діаграм;
- вертикальна та горизонтальна прокрутка;
- прокрутка колесом миші.

СТРУКТУРА АРХІВУ
-----------------
Program\
    ChessDiagramReader.exe
    _internal\

Source\
    ChessDiagramReader_EXE_BUILD.py
    ChessDiagramReader_FINAL_SCROLL.py
    ChessDiagramReader_FINAL_SCROLL_BACKUP.py
    ChessDiagramReader.spec
    fenify-main\

ЗАПУСК
------
Для звичайної роботи відкрити:

Program\ChessDiagramReader.exe

Папку _internal не видаляти і не переміщувати окремо
від ChessDiagramReader.exe.

ВИХІДНИЙ КОД
-------------
Основна фінальна версія:
ChessDiagramReader_FINAL_SCROLL.py

Версія, використана для створення EXE:
ChessDiagramReader_EXE_BUILD.py

Резервна копія:
ChessDiagramReader_FINAL_SCROLL_BACKUP.py

Для розпізнавання шахових діаграм використовується Fenify.

ПРИМІТКА
--------
Ця папка є повною резервною копією Chess Diagram Reader 1.0.
Рекомендується зберігати її копію на іншому диску,
флешці або іншому надійному носії.