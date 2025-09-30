using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Media;
using System.Windows.Forms;

namespace SnakeGame
{
    public class SnakeGame : Form
    {
        enum GameState { MENU, PLAYING, GAME_OVER, HIGH_SCORES, GAME_MODE_SELECTION, PAUSED }
        enum GameMode { CLASSIC, NO_WALLS, TURBO }
        enum Difficulty { EASY, NORMAL, HARD }

        class Tile { public int X, Y; public Color Color; public Tile(int x, int y, Color color) { X = x; Y = y; Color = color; } }

        // Constantes
        const int BOARD_WIDTH = 800;
        const int BOARD_HEIGHT = 600;
        const int TILE_SIZE = 20;
        const string HIGH_SCORES_FILE = "snake_high_scores.txt";
        const int MAX_HIGH_SCORES = 5;

        // Juego
        Tile snakeHead;
        List<Tile> snakeBody;
        Tile food;
        Random random;
        System.Windows.Forms.Timer gameLoop;
        int velocityX, velocityY;
        int score;
        List<int> highScores;
        GameState gameState;
        Difficulty currentDifficulty;
        GameMode currentGameMode;
        SoundPlayer eatSound;
        SoundPlayer gameOverSound;

        // Tamaño lógico del tablero según dificultad (en tiles)
        int boardCols = BOARD_WIDTH / TILE_SIZE;
        int boardRows = BOARD_HEIGHT / TILE_SIZE;
        private int BoardCols => boardCols;
        private int BoardRows => boardRows;

        // Menú
        string[] menuOptions = { "Nueva Partida", "Dificultad", "Puntuaciones", "Modo de juego", "Salir" };
        int selectedOption = 0;
        string[] gameModeOptions = { "Clásico", "Sin Paredes", "Turbo" };
        int selectedGameModeOption = 0;

        // Mensaje temporal
        string temporaryMessage = "";
        System.Windows.Forms.Timer messageTimer;

        public SnakeGame()
        {
            // Form
            this.DoubleBuffered = true;
            this.ClientSize = new Size(BOARD_WIDTH, BOARD_HEIGHT);
            this.BackColor = Color.Black;
            this.KeyPreview = true;
            this.KeyDown += OnKeyDown;
            this.Text = "Snake Game";

            // Inicializaciones
            random = new Random();
            highScores = new List<int>();
            LoadHighScores();
            LoadSounds();

            currentDifficulty = Difficulty.NORMAL;
            currentGameMode = GameMode.CLASSIC;
            gameState = GameState.MENU;

            // Game loop
            gameLoop = new System.Windows.Forms.Timer();
            gameLoop.Tick += GameLoop_Tick;
            UpdateTimerInterval();

            // Mensaje temporal
            messageTimer = new System.Windows.Forms.Timer();
            messageTimer.Interval = 1500;
            messageTimer.Tick += (s, e) => { temporaryMessage = ""; messageTimer.Stop(); Invalidate(); };
        }

        private void LoadSounds()
        {
            try
            {
                eatSound = new SoundPlayer("eat.wav");
                gameOverSound = new SoundPlayer("gameover.wav");
            }
            catch
            {
                // silenciar si no hay archivos
            }
        }

        private void PlaySound(SoundPlayer sp)
        {
            try { sp?.Play(); } catch { }
        }

        private void InitializeGame()
        {
            // Ajustar tamaño lógico del tablero según dificultad (NO cambiamos el tamaño de la ventana)
            (boardCols, boardRows) = DifficultyToBoard(currentDifficulty);

            snakeHead = new Tile(5, 5, DifficultyToColor(currentDifficulty));
            snakeBody = new List<Tile>();
            food = new Tile(10, 10, Color.FromArgb(244, 67, 54));
            velocityX = 0;
            velocityY = 0;
            score = 0;
            PlaceFood();
            UpdateTimerInterval();
        }

        private void LoadHighScores()
        {
            if (File.Exists(HIGH_SCORES_FILE))
            {
                foreach (var line in File.ReadAllLines(HIGH_SCORES_FILE))
                    if (int.TryParse(line, out int s)) highScores.Add(s);
            }
        }

        private void SaveHighScores()
        {
            File.WriteAllLines(HIGH_SCORES_FILE, highScores.ConvertAll(s => s.ToString()));
        }

        private void PlaceFood()
        {
            bool valid = false;
            while (!valid)
            {
                food.X = random.Next(BoardCols);
                food.Y = random.Next(BoardRows);
                valid = true;

                if (snakeHead != null && snakeHead.X == food.X && snakeHead.Y == food.Y) valid = false;
                foreach (var body in snakeBody)
                    if (body.X == food.X && body.Y == food.Y) { valid = false; break; }
            }
        }

        private void GameLoop_Tick(object sender, EventArgs e)
        {
            if (gameState == GameState.PLAYING) Move();
            Invalidate();
        }

        private void Move()
        {
            // Comer comida
            if (snakeHead.X == food.X && snakeHead.Y == food.Y)
            {
                snakeBody.Add(new Tile(food.X, food.Y, InterpolateColor(DifficultyToColor(currentDifficulty), Color.White, 0.3f)));
                PlaceFood();
                score += currentDifficulty == Difficulty.HARD ? 30 :
                         currentDifficulty == Difficulty.NORMAL ? 20 : 10;
                PlaySound(eatSound);
            }

            // Mover cuerpo
            for (int i = snakeBody.Count - 1; i >= 0; i--)
            {
                if (i == 0) { snakeBody[i].X = snakeHead.X; snakeBody[i].Y = snakeHead.Y; }
                else { snakeBody[i].X = snakeBody[i - 1].X; snakeBody[i].Y = snakeBody[i - 1].Y; }
            }

            // Mover cabeza
            snakeHead.X += velocityX;
            snakeHead.Y += velocityY;

            // Modos de juego
            switch (currentGameMode)
            {
                case GameMode.CLASSIC:
                    if (snakeHead.X < 0 || snakeHead.X >= BoardCols || snakeHead.Y < 0 || snakeHead.Y >= BoardRows) GameOver();
                    break;
                case GameMode.NO_WALLS:
                    if (snakeHead.X < 0) snakeHead.X = (BoardCols) - 1;
                    if (snakeHead.X >= BoardCols) snakeHead.X = 0;
                    if (snakeHead.Y < 0) snakeHead.Y = (BoardRows) - 1;
                    if (snakeHead.Y >= BoardRows) snakeHead.Y = 0;
                    break;
                case GameMode.TURBO:
                    if (snakeHead.X < 0 || snakeHead.X >= BoardCols || snakeHead.Y < 0 || snakeHead.Y >= BoardRows) GameOver();
                    break;
            }

            // Colisión con el cuerpo
            foreach (var body in snakeBody)
            {
                if (snakeHead.X == body.X && snakeHead.Y == body.Y) { GameOver(); return; }
            }
        }

        private void GameOver()
        {
            gameState = GameState.GAME_OVER;
            gameLoop.Stop();
            PlaySound(gameOverSound);
            highScores.Add(score);
            highScores.Sort((a, b) => b - a);
            if (highScores.Count > MAX_HIGH_SCORES) highScores = highScores.GetRange(0, MAX_HIGH_SCORES);
            SaveHighScores();
        }

        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            switch (gameState)
            {
                case GameState.MENU:
                    if (e.KeyCode == Keys.Up) selectedOption = (selectedOption - 1 + menuOptions.Length) % menuOptions.Length;
                    else if (e.KeyCode == Keys.Down) selectedOption = (selectedOption + 1) % menuOptions.Length;
                    else if (e.KeyCode == Keys.Enter)
                    {
                        if (selectedOption == 0) // Nueva Partida
                        {
                            InitializeGame();
                            gameState = GameState.PLAYING;
                            gameLoop.Start();
                        }
                        else if (selectedOption == 1) // Dificultad
                        {
                            int n = Enum.GetValues(typeof(Difficulty)).Length;
                            currentDifficulty = (Difficulty)(((int)currentDifficulty + 1) % n);
                            UpdateTimerInterval();
                            ShowTemporaryMessage("Dificultad: " + DifficultyToText(currentDifficulty));
                        }
                        else if (selectedOption == 2) { gameState = GameState.HIGH_SCORES; }
                        else if (selectedOption == 3) { gameState = GameState.GAME_MODE_SELECTION; }
                        else if (selectedOption == 4) { Close(); }
                    }
                    break;

                case GameState.PLAYING:
                    if (e.KeyCode == Keys.Up && velocityY != 1) { velocityX = 0; velocityY = -1; }
                    else if (e.KeyCode == Keys.Down && velocityY != -1) { velocityX = 0; velocityY = 1; }
                    else if (e.KeyCode == Keys.Left && velocityX != 1) { velocityX = -1; velocityY = 0; }
                    else if (e.KeyCode == Keys.Right && velocityX != -1) { velocityX = 1; velocityY = 0; }
                    else if (e.KeyCode == Keys.P) { gameState = GameState.PAUSED; gameLoop.Stop(); }
                    else if (e.KeyCode == Keys.Escape) { gameState = GameState.MENU; gameLoop.Stop(); }
                    break;

                case GameState.GAME_OVER:
                    if (e.KeyCode == Keys.Enter) { gameState = GameState.MENU; }
                    break;

                case GameState.HIGH_SCORES:
                    if (e.KeyCode == Keys.Escape) { gameState = GameState.MENU; }
                    break;

                case GameState.GAME_MODE_SELECTION:
                    if (e.KeyCode == Keys.Up) selectedGameModeOption = (selectedGameModeOption - 1 + gameModeOptions.Length) % gameModeOptions.Length;
                    else if (e.KeyCode == Keys.Down) selectedGameModeOption = (selectedGameModeOption + 1) % gameModeOptions.Length;
                    else if (e.KeyCode == Keys.Enter)
                    {
                        currentGameMode = (GameMode)selectedGameModeOption;
                        UpdateTimerInterval();
                        ShowTemporaryMessage("Modo: " + gameModeOptions[selectedGameModeOption]);
                        gameState = GameState.MENU;
                    }
                    else if (e.KeyCode == Keys.Escape) { gameState = GameState.MENU; }
                    break;

                case GameState.PAUSED:
                    if (e.KeyCode == Keys.P) { gameState = GameState.PLAYING; gameLoop.Start(); }
                    else if (e.KeyCode == Keys.Escape) { gameState = GameState.MENU; gameLoop.Stop(); }
                    break;
            }
            Invalidate();
        }

        // Helpers dificultad
        private (int cols, int rows) DifficultyToBoard(Difficulty d)
        {
            return d switch
            {
                Difficulty.EASY => (20, 15),
                Difficulty.NORMAL => (30, 20),
                Difficulty.HARD => (40, 30),
                _ => (30, 20),
            };
        }

        private string DifficultyToText(Difficulty d)
        {
            return d switch
            {
                Difficulty.EASY => "Fácil",
                Difficulty.NORMAL => "Normal",
                Difficulty.HARD => "Difícil",
                _ => "Desconocida",
            };
        }

        private Color DifficultyToColor(Difficulty d)
        {
            return d switch
            {
                Difficulty.EASY => Color.FromArgb(76, 175, 80),
                Difficulty.NORMAL => Color.FromArgb(255, 193, 7),
                Difficulty.HARD => Color.FromArgb(244, 67, 54),
                _ => Color.White,
            };
        }

        private void UpdateTimerInterval()
        {
            int interval = 100;
            if (currentGameMode == GameMode.TURBO) interval = 50;
            gameLoop.Interval = interval;
        }

        private void ShowTemporaryMessage(string msg)
        {
            temporaryMessage = msg;
            messageTimer.Stop();
            messageTimer.Start();
            Invalidate();
        }

        // --- Dibujo ---
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            switch (gameState)
            {
                case GameState.MENU: DrawMenu(g); break;
                case GameState.PLAYING: DrawGame(g); break;
                case GameState.GAME_OVER: DrawGame(g); DrawGameOver(g); break;
                case GameState.HIGH_SCORES: DrawHighScores(g); break;
                case GameState.GAME_MODE_SELECTION: DrawGameModeMenu(g); break;
                case GameState.PAUSED: DrawGame(g); DrawPause(g); break;
            }

            if (!string.IsNullOrEmpty(temporaryMessage))
                DrawTemporaryMessage(g, temporaryMessage);
        }

        private void DrawMenu(Graphics g)
        {
            Color menuColor = DifficultyToColor(currentDifficulty);

            // Título centrado
            using (Font titleFont = new Font("Arial", 64, FontStyle.Bold))
                DrawCenteredGradientText(g, "SNAKE", titleFont, menuColor, Color.White, 60);

            // Opciones de menú
            for (int i = 0; i < menuOptions.Length; i++)
            {
                string text = menuOptions[i];
                if (i == 1) text += $": {DifficultyToText(currentDifficulty)}";
                bool selected = (i == selectedOption);

                using (Font f = new Font("Arial", selected ? 28 : 22, FontStyle.Bold))
                {
                    Brush brush = selected ? new SolidBrush(menuColor) : Brushes.White;
                    DrawCenteredText(g, text, f, brush, 180 + i * 50);
                }
            }

            // Instrucciones
            using (Font f = new Font("Arial", 16))
                DrawCenteredText(g, "Usa ↑ ↓ para navegar - ENTER para seleccionar", f, Brushes.LightGray, ClientSize.Height - 40);
        }

        private void DrawCenteredGradientText(Graphics g, string text, Font font, Color c1, Color c2, float y)
        {
            SizeF size = g.MeasureString(text, font);
            float x = (ClientSize.Width - size.Width) / 2;
            DrawGradientText(g, text, font, c1, c2, x, y);
        }

        private void DrawCenteredText(Graphics g, string text, Font font, Brush brush, float y)
        {
            SizeF size = g.MeasureString(text, font);
            float x = (ClientSize.Width - size.Width) / 2;
            g.DrawString(text, font, brush, x, y);
        }


        private void DrawGame(Graphics g)
        {
            int boardPixelWidth = BoardCols * TILE_SIZE;
            int boardPixelHeight = BoardRows * TILE_SIZE;
            int offsetX = (ClientSize.Width - boardPixelWidth) / 2;
            int offsetY = (ClientSize.Height - boardPixelHeight) / 2;

            using (Pen p = new Pen(Color.FromArgb(30, 255, 255, 255)))
            {
                for (int x = 0; x <= boardPixelWidth; x += TILE_SIZE)
                    g.DrawLine(p, offsetX + x, offsetY, offsetX + x, offsetY + boardPixelHeight);
                for (int y = 0; y <= boardPixelHeight; y += TILE_SIZE)
                    g.DrawLine(p, offsetX, offsetY + y, offsetX + boardPixelWidth, offsetY + y);
            }

            using (Brush fb = new SolidBrush(food.Color))
            {
                int fx = offsetX + food.X * TILE_SIZE; int fy = offsetY + food.Y * TILE_SIZE;
                g.FillEllipse(fb, fx + 2, fy + 2, TILE_SIZE - 4, TILE_SIZE - 4);
            }

            for (int i = 0; i < snakeBody.Count; i++)
            {
                var seg = snakeBody[i];
                float t = (float)i / Math.Max(1, snakeBody.Count);
                Color c = InterpolateColor(DifficultyToColor(currentDifficulty), Color.Black, t * 0.6f);
                using (Brush b = new SolidBrush(c))
                    g.FillRoundedRectangle(b, new Rectangle(offsetX + seg.X * TILE_SIZE + 1, offsetY + seg.Y * TILE_SIZE + 1, TILE_SIZE - 2, TILE_SIZE - 2), 6);
            }

            using (Brush hb = new SolidBrush(DifficultyToColor(currentDifficulty)))
                g.FillRoundedRectangle(hb, new Rectangle(offsetX + snakeHead.X * TILE_SIZE + 1, offsetY + snakeHead.Y * TILE_SIZE + 1, TILE_SIZE - 2, TILE_SIZE - 2), 6);

            using (Font f = new Font("Arial", 16, FontStyle.Bold))
            {
                g.DrawString($"Puntuación: {score}", f, Brushes.White, 10, 10);
                string diffText = $"Dificultad: {DifficultyToText(currentDifficulty)}";
                SizeF w = g.MeasureString(diffText, f);
                using (Brush hb = new SolidBrush(DifficultyToColor(currentDifficulty)))
                    g.DrawString(diffText, f, hb, ClientSize.Width - w.Width - 12, 10);
            }
        }

        private void DrawGameOver(Graphics g)
        {
            int cy = ClientSize.Height / 2;

            // Título centrado
            using (Font titleFont = new Font("Arial", 56, FontStyle.Bold))
                DrawCenteredGradientText(g, "GAME OVER", titleFont, Color.Red, Color.White, cy - 100);

            // Instrucción centrada
            using (Font f = new Font("Arial", 18, FontStyle.Bold))
                DrawCenteredText(g, "Presiona ENTER para volver al menú", f, Brushes.LightGray, cy + 40);
        }


        private void DrawHighScores(Graphics g)
        {
            int cy = 80;

            // Título centrado
            using (Font titleFont = new Font("Arial", 48, FontStyle.Bold))
                DrawCenteredGradientText(g, "Mejores Puntuaciones", titleFont, Color.Cyan, Color.White, cy);

            // Lista de puntuaciones
            using (Font f = new Font("Arial", 22, FontStyle.Bold))
            {
                for (int i = 0; i < highScores.Count; i++)
                {
                    string line = $"{i + 1}. {highScores[i]}";
                    DrawCenteredText(g, line, f, Brushes.Gold, cy + 80 + i * 40);
                }
            }

            // Instrucción
            using (Font f = new Font("Arial", 16))
                DrawCenteredText(g, "Presiona ESC para volver", f, Brushes.LightGray, ClientSize.Height - 60);
        }


        private void DrawGameModeMenu(Graphics g)
        {
            int cx = ClientSize.Width / 2;
            DrawGradientText(g, "Selecciona Modo de Juego", new Font("Arial", 32, FontStyle.Bold), Color.Cyan, Color.White, cx - 260, 40);

            for (int i = 0; i < gameModeOptions.Length; i++)
            {
                bool sel = i == selectedGameModeOption;
                using (Font f = new Font("Arial", sel ? 28 : 22, FontStyle.Bold))
                {
                    Brush b = sel ? Brushes.Cyan : Brushes.White;
                    DrawGlowString(g, gameModeOptions[i], f, b, cx - 120, 140 + i * 60);
                }
            }

            using (Font f = new Font("Arial", 12))
                g.DrawString("Usa ↑ ↓ y ENTER para seleccionar", f, Brushes.LightGray, cx - 120, ClientSize.Height - 40);
        }

        private void DrawPause(Graphics g)
        {
            int cx = ClientSize.Width / 2;
            int cy = ClientSize.Height / 2;
            DrawGradientText(g, "PAUSA", new Font("Arial", 44, FontStyle.Bold), Color.Yellow, Color.Orange, cx - 100, cy - 100);
            using (Font f = new Font("Arial", 16, FontStyle.Bold))
                g.DrawString("Presiona P para continuar o ESC para menú", f, Brushes.White, cx - 200, cy + 40);
        }

        private void DrawTemporaryMessage(Graphics g, string msg)
        {
            int cx = ClientSize.Width / 2;
            using (Font f = new Font("Arial", 18, FontStyle.Bold))
            {
                SizeF size = g.MeasureString(msg, f);
                g.FillRectangle(new SolidBrush(Color.FromArgb(160, 0, 0, 0)), cx - size.Width / 2 - 10, 90, size.Width + 20, size.Height + 10);
                g.DrawString(msg, f, Brushes.White, cx - size.Width / 2, 95);
            }
        }

        // Dibujado auxiliar
        private void DrawGradientText(Graphics g, string text, Font font, Color c1, Color c2, float x, float y)
        {
            using (GraphicsPath path = new GraphicsPath())
            {
                float emSize = g.DpiY * font.SizeInPoints / 72f;
                path.AddString(text, font.FontFamily, (int)font.Style, emSize, new PointF(x, y), StringFormat.GenericDefault);
                RectangleF bounds = path.GetBounds();
                using (LinearGradientBrush brush = new LinearGradientBrush(bounds, c1, c2, LinearGradientMode.Vertical))
                {
                    g.FillPath(brush, path);
                    g.DrawPath(new Pen(Color.FromArgb(60, 0, 0, 0), 4), path);
                }
            }
        }

        private void DrawGlowString(Graphics g, string text, Font font, Brush brush, float x, float y)
        {
            // Sombra / glow
            g.DrawString(text, font, Brushes.Black, x + 2, y + 2);
            for (int i = 1; i <= 3; i++) g.DrawString(text, font, new SolidBrush(Color.FromArgb(30, 255, 255, 255)), x - i, y - i);
            g.DrawString(text, font, brush, x, y);
        }

        private Color InterpolateColor(Color c1, Color c2, float t)
        {
            t = Math.Min(1f, Math.Max(0f, t));
            int r = (int)(c1.R + (c2.R - c1.R) * t);
            int g = (int)(c1.G + (c2.G - c1.G) * t);
            int b = (int)(c1.B + (c2.B - c1.B) * t);
            return Color.FromArgb(r, g, b);
        }
    }

    // Extensiones de dibujo
    public static class GraphicsExtensions
    {
        public static void FillRoundedRectangle(this Graphics g, Brush brush, Rectangle rect, int radius)
        {
            using (GraphicsPath path = RoundedRect(rect, radius))
            {
                g.FillPath(brush, path);
            }
        }

        private static GraphicsPath RoundedRect(Rectangle baseRect, int radius)
        {
            int diameter = radius * 2;
            GraphicsPath path = new GraphicsPath();
            if (radius <= 0) { path.AddRectangle(baseRect); return path; }
            Rectangle arc = new Rectangle(baseRect.Location, new Size(diameter, diameter));

            // top left
            path.AddArc(arc, 180, 90);
            // top right
            arc.X = baseRect.Right - diameter;
            path.AddArc(arc, 270, 90);
            // bottom right
            arc.Y = baseRect.Bottom - diameter;
            path.AddArc(arc, 0, 90);
            // bottom left
            arc.X = baseRect.Left;
            path.AddArc(arc, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.Run(new SnakeGame());
        }
    }
}
