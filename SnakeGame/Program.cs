using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.IO;
using System.Media;
using System.Windows.Forms;
using System.Text.Json;


namespace SnakeGame
{
    public class Achievement
    {
        public string Id { get; set; }
        public string Nombre { get; set; }
        public string Descripcion { get; set; }
        public bool Desbloqueado { get; set; }

        public Achievement(string id, string nombre, string descripcion)
        {
            Id = id;
            Nombre = nombre;
            Descripcion = descripcion;
            Desbloqueado = false;
        }
    }
    public class AchievementToast
    {
        private string title;
        private string description;
        private int lifeTimeMs = 3500;
        private Stopwatch timer;
        private float opacity = 0f;
        private bool appearing = true;
        public bool IsAlive => timer.ElapsedMilliseconds < lifeTimeMs + 400;

        public AchievementToast(string title, string description)
        {
            this.title = title;
            this.description = description;
            timer = Stopwatch.StartNew();
        }

        public void Draw(Graphics g, int screenWidth)
        {
            float elapsed = timer.ElapsedMilliseconds;

            // Animación de aparición/desaparición
            if (elapsed < 400) opacity = elapsed / 400f;
            else if (elapsed > lifeTimeMs) opacity = 1f - Math.Min(1f, (elapsed - lifeTimeMs) / 400f);
            else opacity = 1f;

            int width = 300;
            int height = 90;
            int x = screenWidth - width - 20;
            int y = 20;

            using (GraphicsPath path = RoundedRect(new Rectangle(x, y, width, height), 16))
            using (LinearGradientBrush bg = new LinearGradientBrush(
                new Rectangle(x, y, width, height),
                Color.FromArgb((int)(220 * opacity), 40, 40, 40),
                Color.FromArgb((int)(180 * opacity), 10, 10, 10),
                LinearGradientMode.Vertical))
            {
                g.FillPath(bg, path);
                g.DrawPath(new Pen(Color.FromArgb((int)(80 * opacity), 255, 255, 255), 2), path);
            }

            using (Font titleFont = new Font("Arial", 16, FontStyle.Bold))
            using (Font descFont = new Font("Arial", 12))
            {
                Brush textBrush = new SolidBrush(Color.FromArgb((int)(255 * opacity), 255, 255, 255));
                g.DrawString("🏆 " + title, titleFont, textBrush, x + 15, y + 15);
                g.DrawString(description, descFont, textBrush, x + 15, y + 45);
            }
        }

        private GraphicsPath RoundedRect(Rectangle baseRect, int radius)
        {
            int diameter = radius * 2;
            GraphicsPath path = new GraphicsPath();
            Rectangle arc = new Rectangle(baseRect.Location, new Size(diameter, diameter));

            path.AddArc(arc, 180, 90);
            arc.X = baseRect.Right - diameter;
            path.AddArc(arc, 270, 90);
            arc.Y = baseRect.Bottom - diameter;
            path.AddArc(arc, 0, 90);
            arc.X = baseRect.Left;
            path.AddArc(arc, 90, 90);
            path.CloseFigure();

            return path;
        }
    
}
    public static class AchievementManager
    {
        private static readonly string FILE_PATH = "achievements.json";
        public static List<Achievement> Logros { get; private set; } = new List<Achievement>();

        public static event Action<Achievement> OnAchievementUnlocked;

        public static void Cargar()
        {
            var baseLogros = new List<Achievement>()
    {
        new Achievement("first_food", "Primer bocado", "Come tu primera comida."),
        new Achievement("score_100", "Serpiente hambrienta", "Alcanza 100 puntos."),
        new Achievement("score_300", "Maestro del control", "Alcanza 300 puntos."),
        new Achievement("turbo_mode", "Velocidad letal", "Juega una partida en modo Turbo."),
        new Achievement("no_walls", "Sin fronteras", "Juega una partida en modo Sin Paredes."),
        new Achievement("hard_mode", "Leyenda del Snake", "Juega una partida en dificultad Difícil."),
        new Achievement("obstacles_mode", "Arquitecto del Caos", "Juega una partida en modo con obstáculos."),
        new Achievement("score_500", "Imparable", "Alcanza 500 puntos."),
        new Achievement("no_death_5", "Intocable", "Come 5 comidas sin morir."),
        new Achievement("perks_mode", "Frutas del diablo", "Juega una partida en modo con perks")
    };

            if (!File.Exists(FILE_PATH))
            {
                Logros = baseLogros;
                Guardar();
                return;
            }

            try
            {
                string json = File.ReadAllText(FILE_PATH);

                var progreso = JsonSerializer.Deserialize<List<Achievement>>(json);

                if (progreso == null || progreso.Count == 0)
                {
                    Logros = baseLogros;
                }
                else
                {
                    // Mezclar base con progreso
                    foreach (var baseA in baseLogros)
                    {
                        var guardado = progreso
                            .Find(x => x.Id == baseA.Id);

                        if (guardado != null)
                        {
                            baseA.Desbloqueado = guardado.Desbloqueado;
                        }
                    }

                    Logros = baseLogros;
                }
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                Logros = baseLogros;
            }

            Guardar();
        }


        public static void Guardar()
        {
            string json = JsonSerializer.Serialize(Logros, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(FILE_PATH, json);
        }

        public static void Desbloquear(string id)
        {
            var logro = Logros.Find(a => a.Id == id);
            if (logro != null && !logro.Desbloqueado)
            {
                logro.Desbloqueado = true;
                Guardar();
                OnAchievementUnlocked?.Invoke(logro);
            }
        }
    }
    public class SnakeGame : Form
    {
        enum GameState { MENU, PLAYING, GAME_OVER, HIGH_SCORES, GAME_MODE_SELECTION, PAUSED, SKIN_SELECTION, ACHIEVEMENTS }
        enum GameMode { CLASSIC, NO_WALLS, TURBO, OBSTACLES, PERKS, DOUBLE }
        enum Difficulty { EASY, NORMAL, HARD }
        enum SnakeSkin {  VERDE, AZUL, ROJA, MORADA, ARCOIRIS }
        enum PowerUpType {  NORMAL, DOUBLE, TRIPLE, REVERSE }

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
        Tile snakeHead2;
        List<Tile> snakeBody2;
        Tile food;
        PowerUpType currentFoodType = PowerUpType.NORMAL;
        Random random;
        System.Windows.Forms.Timer gameLoop;
        int velocityX, velocityY;
        int velocityX2, velocityY2;
        int score;
        int comboFood;
        List<int> highScores;
        List<AchievementToast> activeToasts;
        GameState gameState;
        Difficulty currentDifficulty;
        GameMode currentGameMode;
        SoundPlayer eatSound;
        SoundPlayer gameOverSound;
        List<Tile> obstacles;
        bool reverseControls = false;
        int scoreMultiplier = 1;
        int powerUpTimer = 0;
        int ignoreSelfCollisionFrames = 0;
        bool doubleSnakeMode = true; // o según modo

        // Tamaño lógico del tablero según dificultad (en tiles)
        int boardCols = BOARD_WIDTH / TILE_SIZE;
        int boardRows = BOARD_HEIGHT / TILE_SIZE;
        private int BoardCols => boardCols;
        private int BoardRows => boardRows;

        // Menú
        string[] menuOptions = { "Nueva Partida", "Dificultad", "Puntuaciones", "Modo de juego", "Logros", "Skin", "Salir" };
        int selectedOption = 0;
        string[] gameModeOptions = { "Clásico", "Sin Paredes", "Turbo", "Con Obstáculos", "Con Perks", "Doble Serpiente" };
        int selectedGameModeOption = 0;
        string[] snakeSkinOptions = { "Verde", "Azul", "Roja", "Morada", "Arcoiris" };
        int selectedSnakeSkinOption = 0;
        SnakeSkin currentSkin = SnakeSkin.VERDE;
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
            activeToasts = new List<AchievementToast>();
            LoadHighScores();
            LoadSounds();
            AchievementManager.Cargar();
            AchievementManager.OnAchievementUnlocked += MostrarNotificacionLogro;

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
        private void MostrarNotificacionLogro(Achievement logro)
        {
            activeToasts.Add(new AchievementToast(logro.Nombre, logro.Descripcion));
        }
        private void GenerateFoodType()
        {
            // Por defecto siempre normal
            currentFoodType = PowerUpType.NORMAL;
            food.Color = Color.FromArgb(244, 67, 54);

            // Solo perks genera especiales
            if (currentGameMode != GameMode.PERKS)
                return;

            int roll = random.Next(0, 100);

            if (roll <= 50) // 50%
            {
                currentFoodType = PowerUpType.NORMAL;
                food.Color = Color.FromArgb(244, 67, 54);
            }
            else if (roll > 50 && roll < 70)
            {
                currentFoodType = PowerUpType.DOUBLE;
                food.Color = Color.Gold;
            }
            else if (roll > 70 && roll < 90)
            {
                currentFoodType = PowerUpType.TRIPLE;
                food.Color = Color.Orange;
            }
            else
            {
                currentFoodType = PowerUpType.REVERSE;
                food.Color = Color.MediumPurple;
            }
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
            obstacles = new List<Tile>();
            food = new Tile(10, 10, Color.FromArgb(244, 67, 54));
            velocityX = 0;
            velocityY = 0;
            velocityX2 = -velocityX;
            velocityY2 = -velocityY;
            score = 0;
            comboFood = 0;
            PlaceFood();
            UpdateTimerInterval();
            if (currentGameMode == GameMode.TURBO)
                AchievementManager.Desbloquear("turbo_mode");
            if (currentGameMode == GameMode.NO_WALLS)
                AchievementManager.Desbloquear("no_walls");
            if (currentDifficulty == Difficulty.HARD)
                AchievementManager.Desbloquear("hard_mode");
            if (currentGameMode == GameMode.OBSTACLES)
                if (currentDifficulty == Difficulty.EASY)
                    GenerateObstacles(25);
                else if (currentDifficulty == Difficulty.NORMAL)
                    GenerateObstacles(50);
                else if (currentDifficulty == Difficulty.HARD)
                    GenerateObstacles(125);
                    AchievementManager.Desbloquear("obstacles_mode");
            if (currentGameMode == GameMode.PERKS)
                AchievementManager.Desbloquear("perks_mode");
            // Reset perks
            reverseControls = false;
            scoreMultiplier = 1;
            powerUpTimer = 0;
            currentFoodType = PowerUpType.NORMAL;
            if (currentGameMode == GameMode.DOUBLE)
            {
                snakeHead2 = new Tile(
                    BoardCols - 1 - snakeHead.X,
                    BoardRows - 1 - snakeHead.Y,
                    Color.Cyan
                );

                snakeBody2 = new List<Tile>();
                velocityX2 = 0;
                velocityY2 = 0;
            }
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

        private bool IsTrapCell(int x, int y)
        {
            int walls = 0;

            // Arriba
            if (y == 0 || IsObstacle(x, y - 1)) walls++;
            // Abajo
            if (y == BoardRows - 1 || IsObstacle(x, y + 1)) walls++;
            // Izquierda
            if (x == 0 || IsObstacle(x - 1, y)) walls++;
            // Derecha
            if (x == BoardCols - 1 || IsObstacle(x + 1, y)) walls++;

            // Si tiene 3 o más paredes → trampa
            return walls >= 3;
        }

        private bool HasTrapZones()
        {
            for (int x = 0; x < BoardCols; x++)
            {
                for (int y = 0; y < BoardRows; y++)
                {
                    if (IsObstacle(x, y)) continue;

                    if (IsTrapCell(x, y))
                        return true;
                }
            }

            return false;
        }

        private void PlaceFood()
        {
            int tries = 0;
            const int MAX_TRIES = 500;

            while (tries++ < MAX_TRIES)
            {
                int x = random.Next(BoardCols);
                int y = random.Next(BoardRows);

                bool valid = true;

                // Cabeza
                if (snakeHead.X == x && snakeHead.Y == y)
                    valid = false;

                // Cuerpo
                foreach (var b in snakeBody)
                    if (b.X == x && b.Y == y)
                        valid = false;

                // Obstáculo
                if (IsObstacle(x, y))
                    valid = false;

                if (!valid)
                    continue;

                food.X = x;
                food.Y = y;

                // En modo obstáculos: verificar camino
                if (currentGameMode == GameMode.OBSTACLES)
                {
                    if (IsTrapCell(x, y))
                        continue;

                    if (!CanReachFood())
                        continue;
                }
                if (currentGameMode == GameMode.PERKS)
                    GenerateFoodType();
                else
                    currentFoodType = PowerUpType.NORMAL;
                return;
            }
            // Si no encontró sitio válido → fin del juego
            GameOver();
        }

        private bool CanReachFood()
        {
            bool[,] visited = new bool[BoardCols, BoardRows];
            Queue<Point> queue = new Queue<Point>();

            // Empezamos desde la cabeza
            queue.Enqueue(new Point(snakeHead.X, snakeHead.Y));
            visited[snakeHead.X, snakeHead.Y] = true;

            while (queue.Count > 0)
            {
                Point p = queue.Dequeue();

                // Llegamos a la comida
                if (p.X == food.X && p.Y == food.Y)
                    return true;

                // Direcciones
                int[] dx = { 1, -1, 0, 0 };
                int[] dy = { 0, 0, 1, -1 };

                for (int i = 0; i < 4; i++)
                {
                    int nx = p.X + dx[i];
                    int ny = p.Y + dy[i];

                    // Dentro del tablero
                    if (nx < 0 || ny < 0 || nx >= BoardCols || ny >= BoardRows)
                        continue;

                    if (visited[nx, ny])
                        continue;

                    // ¿Es obstáculo?
                    if (IsObstacle(nx, ny))
                        continue;

                    // ¿Es cuerpo?
                    bool blocked = false;
                    foreach (var b in snakeBody)
                    {
                        if (b.X == nx && b.Y == ny)
                        {
                            blocked = true;
                            break;
                        }
                    }

                    if (blocked)
                        continue;

                    visited[nx, ny] = true;
                    queue.Enqueue(new Point(nx, ny));
                }
            }

            return false;
        }
        private bool IsObstacle(int x, int y)
        {
            if (currentGameMode != GameMode.OBSTACLES || obstacles == null)
                return false;

            foreach (var o in obstacles)
            {
                if (o.X == x && o.Y == y)
                    return true;
            }

            return false;
        }

        private void GenerateObstacles(int count)
        {
            obstacles.Clear();

            int tries = 0;

            while (obstacles.Count < count && tries++ < 1000)
            {
                int x = random.Next(BoardCols);
                int y = random.Next(BoardRows);

                // Zona inicial segura
                if (Math.Abs(x - snakeHead.X) < 3 &&
                    Math.Abs(y - snakeHead.Y) < 3)
                    continue;

                if (IsObstacle(x, y))
                    continue;

                var temp = new Tile(x, y, Color.Gray);
                obstacles.Add(temp);

                // Validaciones
                if (HasTrapZones() || !CanReachFoodArea())
                {
                    obstacles.Remove(temp);
                }
            }
        }


        private bool CanReachFoodArea()
        {
            bool[,] visited = new bool[BoardCols, BoardRows];
            Queue<Point> queue = new Queue<Point>();

            queue.Enqueue(new Point(snakeHead.X, snakeHead.Y));
            visited[snakeHead.X, snakeHead.Y] = true;

            int reachable = 0;

            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                reachable++;

                int[] dx = { 1, -1, 0, 0 };
                int[] dy = { 0, 0, 1, -1 };

                for (int i = 0; i < 4; i++)
                {
                    int nx = p.X + dx[i];
                    int ny = p.Y + dy[i];

                    if (nx < 0 || ny < 0 || nx >= BoardCols || ny >= BoardRows)
                        continue;

                    if (visited[nx, ny])
                        continue;

                    if (IsObstacle(nx, ny))
                        continue;

                    visited[nx, ny] = true;
                    queue.Enqueue(new Point(nx, ny));
                }
            }

            // Debe haber al menos 40% del mapa libre conectado
            int total = BoardCols * BoardRows;
            return reachable > total * 0.4;
        }

        private void GameLoop_Tick(object sender, EventArgs e)
        {
            if (currentGameMode == GameMode.PERKS)
                UpdatePowerUps();
            if (gameState == GameState.PLAYING)
                if (gameState == GameState.PLAYING)
                {
                    if (ignoreSelfCollisionFrames > 0)
                        ignoreSelfCollisionFrames--;

                    Move();
                    Invalidate();
                }
        }
        private void UpdatePowerUps()
        {
            if (powerUpTimer > 0)
            {
                powerUpTimer--;

                if (powerUpTimer == 0)
                {
                    reverseControls = false;
                    scoreMultiplier = 1;
                }
            }
        }

        private void Move()
        {
            // Comer comida
            bool eat1 = snakeHead.X == food.X && snakeHead.Y == food.Y;
            bool eat2 = currentGameMode == GameMode.DOUBLE &&
                        snakeHead2.X == food.X && snakeHead2.Y == food.Y;

            if (eat1 || eat2)
            {
                ApplyPowerUp();
                snakeBody.Add(new Tile(food.X, food.Y, InterpolateColor(DifficultyToColor(currentDifficulty), Color.White, 0.3f)));
                if (currentGameMode == GameMode.DOUBLE)
                    snakeBody2.Add(new Tile(food.X, food.Y, Color.LightBlue));
                PlaceFood();

                int puntosGanados = currentDifficulty == Difficulty.HARD ? 30 :
                                    currentDifficulty == Difficulty.NORMAL ? 20 : 10;
                score += puntosGanados;
                PlaySound(eatSound);
                comboFood++;
                
                // --- Lógica de logros ---
                if (!AchievementManager.Logros.Find(a => a.Id == "first_food").Desbloqueado)
                    AchievementManager.Desbloquear("first_food");

                if (score >= 100)
                    AchievementManager.Desbloquear("score_100");

                if (score >= 300)
                    AchievementManager.Desbloquear("score_300");

                if (comboFood >= 5)
                    AchievementManager.Desbloquear("no_death_5");

                if (snakeBody.Count >= 20)
                    AchievementManager.Desbloquear("long_snake");

                if (score >= 500)
                    AchievementManager.Desbloquear("score_500");

            }
            
            if (currentGameMode == GameMode.PERKS && velocityX == 0 && velocityY == 0)
                velocityX = 1;

            // Mover cuerpo
            for (int i = snakeBody.Count - 1; i >= 0; i--)
            {
                if (i == 0) { snakeBody[i].X = snakeHead.X; snakeBody[i].Y = snakeHead.Y; }
                else { snakeBody[i].X = snakeBody[i - 1].X; snakeBody[i].Y = snakeBody[i - 1].Y; }
            }
            
            // Mover cabeza
            snakeHead.X += velocityX;
            snakeHead.Y += velocityY;

            if (currentGameMode == GameMode.DOUBLE)
            {
                for (int i = snakeBody2.Count - 1; i >= 0; i--)
                {
                    if (i == 0)
                    {
                        snakeBody2[i].X = snakeHead2.X;
                        snakeBody2[i].Y = snakeHead2.Y;
                    }
                    else
                    {
                        snakeBody2[i].X = snakeBody2[i - 1].X;
                        snakeBody2[i].Y = snakeBody2[i - 1].Y;
                    }
                }

                snakeHead2.X += velocityX2;
                snakeHead2.Y += velocityY2;
            }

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
                case GameMode.OBSTACLES:
                    if (snakeHead.X < 0 || snakeHead.X >= BoardCols || snakeHead.Y < 0 || snakeHead.Y >= BoardRows) GameOver();
                    break;
                case GameMode.PERKS:
                    if (snakeHead.X < 0 || snakeHead.X >= BoardCols || snakeHead.Y < 0 || snakeHead.Y >= BoardRows) GameOver();
                    break;
                case GameMode.DOUBLE:
                    if (snakeHead.X < 0 || snakeHead.X >= BoardCols || snakeHead.Y < 0 || snakeHead.Y >= BoardRows) GameOver();
                    if (snakeHead2.X < 0 || snakeHead2.X >= BoardCols || snakeHead2.Y < 0 || snakeHead2.Y >= BoardRows) GameOver();
                    break;
            }

            // Colisión con el cuerpo
            if (ignoreSelfCollisionFrames == 0)
            {
                foreach (var body in snakeBody)
                {
                    if (snakeHead.X == body.X &&
                        snakeHead.Y == body.Y)
                    {
                        GameOver();
                        return;
                    }
                }
            }

            if (currentGameMode == GameMode.OBSTACLES)
            {
                foreach (var o in obstacles)
                {
                    if (snakeHead.X == o.X && snakeHead.Y == o.Y)
                    {
                        GameOver();
                        return;
                    }
                }
            }
            if (currentGameMode == GameMode.DOUBLE)
            {
                foreach (var b in snakeBody)
                    if (snakeHead2.X == b.X && snakeHead2.Y == b.Y)
                        GameOver();

                foreach (var b in snakeBody2)
                    if (snakeHead.X == b.X && snakeHead.Y == b.Y)
                        GameOver();

                if (snakeHead.X == snakeHead2.X && snakeHead.Y == snakeHead2.Y)
                    GameOver();
            }

        }
        private void ApplyPowerUp()
        {
            if (currentGameMode != GameMode.PERKS)
                return;

            int basePoints =
                currentDifficulty == Difficulty.HARD ? 30 :
                currentDifficulty == Difficulty.NORMAL ? 20 : 10;

            score += basePoints * scoreMultiplier;

            switch (currentFoodType)
            {
                case PowerUpType.DOUBLE:
                    scoreMultiplier = 2;
                    powerUpTimer = 300; // 5 seg aprox
                    break;

                case PowerUpType.TRIPLE:
                    scoreMultiplier = 3;
                    powerUpTimer = 300;
                    break;

                case PowerUpType.REVERSE:
                    ReverseSnake();
                    ignoreSelfCollisionFrames = 2;
                    break;

                case PowerUpType.NORMAL:
                default:
                    break;
            }
        }
        private void ReverseSnake()
        {
            // Guardar cabeza
            Tile oldHead = snakeHead;

            // Nueva cabeza = último segmento
            Tile newHead = snakeBody[snakeBody.Count - 1];

            // Quitar último
            snakeBody.RemoveAt(snakeBody.Count - 1);

            // Insertar antigua cabeza como cuerpo
            snakeBody.Insert(0, oldHead);

            // Nueva cabeza
            snakeHead = newHead;

            // Invertir cuerpo
            snakeBody.Reverse();

            // Cambiar dirección
            velocityX = -velocityX;
            velocityY = -velocityY;
        }

        private void GameOver()
        {
            comboFood = 0;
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
                        else if (selectedOption == 4) { gameState = GameState.ACHIEVEMENTS; }
                        else if (selectedOption == 5) { gameState = GameState.SKIN_SELECTION;  }
                        else if (selectedOption == 6) { Close(); }
                    }
                    break;

                case GameState.PLAYING:
                    if (currentGameMode == GameMode.DOUBLE)
                    {
                        if (e.KeyCode == Keys.Up && velocityY != 1)
                        {
                            velocityX = 0;
                            velocityX2 = -velocityX;
                            velocityY = -1;
                            velocityY2 = -velocityY;
                        }
                        else if (e.KeyCode == Keys.Down && velocityY != -1)
                        {
                            velocityX = 0;
                            velocityX2 = -velocityX;
                            velocityY = 1;
                            velocityY2 = -velocityY;
                        }
                        else if (e.KeyCode == Keys.Left && velocityX != 1)
                        {
                            velocityX = -1;
                            velocityX2 = -velocityX;
                            velocityY = 0;
                            velocityY2 = -velocityY;
                        }
                        else if (e.KeyCode == Keys.Right && velocityX != -1)
                        {
                            velocityX = 1;
                            velocityX2 = -velocityX;
                            velocityY = 0;
                            velocityY2 = -velocityY;
                        }
                    }
                        // ----- CONTROLES CON PERKS -----
                        if (currentGameMode == GameMode.PERKS)
                    {
                        int dir = reverseControls ? -1 : 1;

                        if (e.KeyCode == Keys.Up && velocityY != 1 * dir)
                        {
                            velocityX = 0;
                            velocityY = -1 * dir;
                        }
                        else if (e.KeyCode == Keys.Down && velocityY != -1 * dir)
                        {
                            velocityX = 0;
                            velocityY = 1 * dir;
                        }
                        else if (e.KeyCode == Keys.Left && velocityX != 1 * dir)
                        {
                            velocityX = -1 * dir;
                            velocityY = 0;
                        }
                        else if (e.KeyCode == Keys.Right && velocityX != -1 * dir)
                        {
                            velocityX = 1 * dir;
                            velocityY = 0;
                        }
                    }
                    // ----- CONTROLES NORMALES -----
                    else
                    {
                        if (e.KeyCode == Keys.Up && velocityY != 1)
                        {
                            velocityX = 0;
                            velocityY = -1;
                        }
                        else if (e.KeyCode == Keys.Down && velocityY != -1)
                        {
                            velocityX = 0;
                            velocityY = 1;
                        }
                        else if (e.KeyCode == Keys.Left && velocityX != 1)
                        {
                            velocityX = -1;
                            velocityY = 0;
                        }
                        else if (e.KeyCode == Keys.Right && velocityX != -1)
                        {
                            velocityX = 1;
                            velocityY = 0;
                        }
                    }

                    // ----- PAUSA Y SALIR (COMÚN A TODOS) -----
                    if (e.KeyCode == Keys.P)
                    {
                        gameState = GameState.PAUSED;
                        gameLoop.Stop();
                    }
                    else if (e.KeyCode == Keys.Escape)
                    {
                        gameState = GameState.MENU;
                        gameLoop.Stop();
                    }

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
                case GameState.SKIN_SELECTION:
                    if (e.KeyCode == Keys.Up)
                        selectedSnakeSkinOption = (selectedSnakeSkinOption - 1 + snakeSkinOptions.Length) % snakeSkinOptions.Length;
                    else if (e.KeyCode == Keys.Down)
                        selectedSnakeSkinOption = (selectedSnakeSkinOption + 1) % snakeSkinOptions.Length;
                    else if (e.KeyCode == Keys.Enter)
                    {
                        currentSkin = (SnakeSkin)selectedSnakeSkinOption;
                        ShowTemporaryMessage("Skin: " + snakeSkinOptions[selectedSnakeSkinOption]);
                        gameState = GameState.MENU;
                    }
                    else if (e.KeyCode == Keys.Escape)
                        gameState = GameState.MENU;
                    break;
                case GameState.ACHIEVEMENTS:
                    if (e.KeyCode == Keys.Escape)
                        gameState = GameState.MENU;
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
        private Color SkinToColor(SnakeSkin skin)
        {
            return skin switch
            {
                SnakeSkin.VERDE => Color.FromArgb(76, 175, 80),
                SnakeSkin.AZUL => Color.FromArgb(33, 150, 243),
                SnakeSkin.ROJA => Color.FromArgb(244, 67, 54),
                SnakeSkin.MORADA => Color.FromArgb(156, 39, 176),
                SnakeSkin.ARCOIRIS => Color.White, // Se dibuja especial
                _ => Color.White,
            };
        }


        private void UpdateTimerInterval()
        {
            int interval;

            if (currentGameMode == GameMode.TURBO)
            {
                // Velocidad según dificultad
                interval = currentDifficulty switch
                {
                    Difficulty.EASY => 70,   // más lento
                    Difficulty.NORMAL => 50, // velocidad media
                    Difficulty.HARD => 35,   // súper rápido
                    _ => 55
                };
            }
            else
            {
                // Modo normal o sin paredes
                interval = currentDifficulty switch
                {
                    Difficulty.EASY => 110,
                    Difficulty.NORMAL => 90,
                    Difficulty.HARD => 60,
                    _ => 100
                };
            }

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
                case GameState.ACHIEVEMENTS: DrawAchievements(g); break;
                case GameState.GAME_MODE_SELECTION: DrawGameModeMenu(g); break;
                case GameState.SKIN_SELECTION: DrawSkinMenu(g); break;
                case GameState.PAUSED: DrawGame(g); DrawPause(g); break;
            }
            int toastY = 20;
            for (int i = activeToasts.Count - 1; i >= 0; i--)
            {
                var toast = activeToasts[i];
                if (!toast.IsAlive) { activeToasts.RemoveAt(i); continue; }
                toast.Draw(e.Graphics, ClientSize.Width);
                toastY += 100; // distancia vertical entre toasts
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
            // --- Fondo con degradado suave ---
            using (LinearGradientBrush bg = new LinearGradientBrush(ClientRectangle,
                Color.FromArgb(20, 20, 20), Color.FromArgb(45, 45, 45), LinearGradientMode.ForwardDiagonal))
            {
                g.FillRectangle(bg, ClientRectangle);
            }

            // Tamaño del tablero y posición centrada
            int boardPixelWidth = BoardCols * TILE_SIZE;
            int boardPixelHeight = BoardRows * TILE_SIZE;
            int offsetX = (ClientSize.Width - boardPixelWidth) / 2;
            int offsetY = (ClientSize.Height - boardPixelHeight) / 2;

            // --- Fondo con patrón tipo tablero (mejor visibilidad) ---
            for (int y = 0; y < BoardRows; y++)
            {
                for (int x = 0; x < BoardCols; x++)
                {
                    bool esPar = (x + y) % 2 == 0;
                    Color baseColor = esPar
                        ? Color.FromArgb(35, 255, 255, 255)
                        : Color.FromArgb(15, 255, 255, 255);
                    using (Brush cellBrush = new SolidBrush(baseColor))
                    {
                        g.FillRectangle(cellBrush,
                            offsetX + x * TILE_SIZE,
                            offsetY + y * TILE_SIZE,
                            TILE_SIZE,
                            TILE_SIZE);
                    }
                }
            }

            // --- Líneas del grid más visibles ---
            using (Pen gridPen = new Pen(Color.FromArgb(70, 255, 255, 255), 1))
            {
                for (int x = 0; x <= boardPixelWidth; x += TILE_SIZE)
                    g.DrawLine(gridPen, offsetX + x, offsetY, offsetX + x, offsetY + boardPixelHeight);
                for (int y = 0; y <= boardPixelHeight; y += TILE_SIZE)
                    g.DrawLine(gridPen, offsetX, offsetY + y, offsetX + boardPixelWidth, offsetY + y);
            }

            // --- Borde brillante alrededor del tablero ---
            using (Pen borderPen = new Pen(Color.FromArgb(150, 255, 255, 255), 2))
            {
                g.DrawRectangle(borderPen, offsetX, offsetY, boardPixelWidth, boardPixelHeight);
            }

            // --- Dibujar obstáculos ---
            if (currentGameMode == GameMode.OBSTACLES)
            {
                foreach (var o in obstacles)
                {
                    using (Brush b = new SolidBrush(Color.DarkRed))
                    {
                        g.FillRectangle(b,
                            offsetX + o.X * TILE_SIZE + 2,
                            offsetY + o.Y * TILE_SIZE + 2,
                            TILE_SIZE - 4,
                            TILE_SIZE - 4);
                    }
                }
            }

            // --- Dibujar cuerpo serpiente 2 (si aplica) ---
            if (currentGameMode == GameMode.DOUBLE)
            {
                foreach (var seg in snakeBody2)
                {
                    using (Brush b = new SolidBrush(Color.LightBlue))
                    {
                        g.FillRoundedRectangle(b,
                            new Rectangle(offsetX + seg.X * TILE_SIZE + 1,
                                          offsetY + seg.Y * TILE_SIZE + 1,
                                          TILE_SIZE - 2,
                                          TILE_SIZE - 2),
                            6);
                    }
                }

                using (Brush hb = new SolidBrush(Color.Cyan))
                {
                    g.FillRoundedRectangle(hb,
                        new Rectangle(offsetX + snakeHead2.X * TILE_SIZE + 1,
                                      offsetY + snakeHead2.Y * TILE_SIZE + 1,
                                      TILE_SIZE - 2,
                                      TILE_SIZE - 2),
                        6);
                }
            }

            // --- Dibujar la comida ---
            using (Brush fb = new SolidBrush(food.Color))
            {
                int fx = offsetX + food.X * TILE_SIZE;
                int fy = offsetY + food.Y * TILE_SIZE;
                g.FillEllipse(fb, fx + 2, fy + 2, TILE_SIZE - 4, TILE_SIZE - 4);
            }

            // --- Dibujar el cuerpo de la serpiente ---
            if (currentSkin == SnakeSkin.ARCOIRIS)
            {
                double cycleMs = 4000.0;
                double basePhase = (Environment.TickCount % cycleMs) / cycleMs;

                for (int i = 0; i < snakeBody.Count; i++)
                {
                    var seg = snakeBody[i];
                    // Cada segmento tiene un pequeño desfase progresivo (0.02 → 7.2°)
                    double offset = i * 0.02;
                    double hue = ((basePhase - offset + 1.0) % 1.0) * 360.0;

                    Color c = FromHSV(hue, 1.0, 1.0);
                    using (Brush b = new SolidBrush(c))
                    {
                        g.FillRoundedRectangle(b,
                            new Rectangle(offsetX + seg.X * TILE_SIZE + 1,
                                          offsetY + seg.Y * TILE_SIZE + 1,
                                          TILE_SIZE - 2,
                                          TILE_SIZE - 2),
                            6);
                    }
                }
            }
            else
            {
                // Otras skins normales
                for (int i = 0; i < snakeBody.Count; i++)
                {
                    var seg = snakeBody[i];
                    float t = (float)i / Math.Max(1, snakeBody.Count);
                    Color baseC = SkinToColor(currentSkin);
                    Color c = InterpolateColor(baseC, Color.Black, t * 0.6f);
                    using (Brush b = new SolidBrush(c))
                    {
                        g.FillRoundedRectangle(b,
                            new Rectangle(offsetX + seg.X * TILE_SIZE + 1,
                                          offsetY + seg.Y * TILE_SIZE + 1,
                                          TILE_SIZE - 2,
                                          TILE_SIZE - 2),
                            6);
                    }
                }
            }


            // --- Dibujar la cabeza de la serpiente ---
            Color snakeColor = SkinToColor(currentSkin);
            if (currentSkin == SnakeSkin.ARCOIRIS)
            {
                double cycleMs = 4000.0; // mismo valor que el cuerpo
                double phase = (Environment.TickCount % cycleMs) / cycleMs;
                double hue = (phase * 360.0) % 360.0;
                snakeColor = FromHSV(hue, 1.0, 1.0);
            }
            using (Brush hb = new SolidBrush(snakeColor))
            {
                g.FillRoundedRectangle(hb,
                    new Rectangle(offsetX + snakeHead.X * TILE_SIZE + 1,
                                  offsetY + snakeHead.Y * TILE_SIZE + 1,
                                  TILE_SIZE - 2,
                                  TILE_SIZE - 2),
                    6);
            }

            // --- HUD (puntuación y dificultad) ---
            using (Font f = new Font("Arial", 16, FontStyle.Bold))
            {
                g.DrawString($"Puntuación: {score}", f, Brushes.White, 10, 10);

                string diffText = $"Dificultad: {DifficultyToText(currentDifficulty)}";
                SizeF w = g.MeasureString(diffText, f);
                using (Brush diffBrush = new SolidBrush(DifficultyToColor(currentDifficulty)))
                {
                    g.DrawString(diffText, f, diffBrush, ClientSize.Width - w.Width - 12, 10);
                }
            }
            
        }

        private void DrawSkinMenu(Graphics g)
        {
            int cx = ClientSize.Width / 2;

            DrawGradientText(g, "Selecciona Skin de la Serpiente",
                new Font("Arial", 32, FontStyle.Bold), Color.LightGreen, Color.White, cx - 340, 50);

            for (int i = 0; i < snakeSkinOptions.Length; i++)
            {
                bool sel = i == selectedSnakeSkinOption;
                Color color = SkinToColor((SnakeSkin)i);
                if (currentSkin == SnakeSkin.ARCOIRIS && i == (int)SnakeSkin.ARCOIRIS)
                    color = FromHSV((DateTime.Now.Millisecond / 1000.0) * 360, 1.0, 1.0);

                using (Font f = new Font("Arial", sel ? 28 : 22, FontStyle.Bold))
                using (Brush b = new SolidBrush(color))
                {
                    DrawGlowString(g, snakeSkinOptions[i], f, b, cx - 120, 150 + i * 60);
                }
            }

            using (Font f = new Font("Arial", 14))
                g.DrawString("Usa ↑ ↓ y ENTER para seleccionar - ESC para volver",
                    f, Brushes.LightGray, cx - 220, ClientSize.Height - 50);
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
        private Color FromHSV(double hue, double saturation, double value)
        {
            int hi = Convert.ToInt32(Math.Floor(hue / 60)) % 6;
            double f = hue / 60 - Math.Floor(hue / 60);

            value = value * 255;
            int v = Convert.ToInt32(value);
            int p = Convert.ToInt32(value * (1 - saturation));
            int q = Convert.ToInt32(value * (1 - f * saturation));
            int t = Convert.ToInt32(value * (1 - (1 - f) * saturation));

            return hi switch
            {
                0 => Color.FromArgb(255, v, t, p),
                1 => Color.FromArgb(255, q, v, p),
                2 => Color.FromArgb(255, p, v, t),
                3 => Color.FromArgb(255, p, q, v),
                4 => Color.FromArgb(255, t, p, v),
                _ => Color.FromArgb(255, v, p, q),
            };
        }
        private void DrawAchievements(Graphics g)
        {
            using (Font titleFont = new Font("Arial", 40, FontStyle.Bold))
                DrawCenteredGradientText(g, "Logros", titleFont, Color.Gold, Color.White, 60);

            using (Font f = new Font("Arial", 18, FontStyle.Bold))
            {
                int y = 150;
                foreach (var a in AchievementManager.Logros)
                {
                    string status = a.Desbloqueado ? "✅" : "❌";
                    DrawCenteredText(g, $"{status} {a.Nombre} - {a.Descripcion}", f,
                        a.Desbloqueado ? Brushes.LightGreen : Brushes.Gray, y);
                    y += 40;
                }
            }

            using (Font f = new Font("Arial", 14))
                DrawCenteredText(g, "Presiona ESC para volver", f, Brushes.LightGray, ClientSize.Height - 50);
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
