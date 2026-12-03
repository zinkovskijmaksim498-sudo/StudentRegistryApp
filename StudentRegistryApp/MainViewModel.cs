using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Data;
using System.Windows.Input;

namespace StudentRegistryApp
{
    public sealed class MainViewModel : ValidatableObject
    {
        private const string FileName = "students.json";
        private const int MinAge = 15, MaxAge = 100, MinMass = 30, MaxMass = 250, MinMark = 1, MaxMark = 5;

        private StudentGroup _group = new();
        private string _name = "", _age = "18", _mass = "65", _marks = "4 5";
        private string _search = "", _minAverage = "", _sortKey = "name", _status = "", _summary = "";
        private double _minAverageValue;
        private Student? _selected;

        public MainViewModel()
        {
            View = new ListCollectionView(Students);
            View.Filter = item => item is Student s
                && s.Name.Contains(Search.Trim(), StringComparison.CurrentCultureIgnoreCase)
                && s.AverageMark >= _minAverageValue;

            AddCommand = new RelayCommand(Add);
            UpdateCommand = new RelayCommand(Update, () => Selected != null);
            RemoveCommand = new RelayCommand(Remove, () => Selected != null);
            SortCommand = new RelayCommand(Sort);
            SaveCommand = new RelayCommand(Save);
            LoadCommand = new RelayCommand(Load);
            Sort();
        }

        public ObservableCollection<Student> Students { get; } = new();
        public ListCollectionView View { get; }
        public IEnumerable<string> SortKeys => StudentSorting.Comparisons.Keys;

        public string Name { get => _name; set => Set(ref _name, value); }
        public string Age { get => _age; set => Set(ref _age, value); }
        public string Mass { get => _mass; set => Set(ref _mass, value); }
        public string Marks { get => _marks; set => Set(ref _marks, value); }
        public string SortKey { get => _sortKey; set => Set(ref _sortKey, value); }
        public string Status { get => _status; private set => Set(ref _status, value); }
        public string Summary { get => _summary; private set => Set(ref _summary, value); }

        public string Search
        {
            get => _search;
            set { if (Set(ref _search, value)) View.Refresh(); }
        }

        public string MinAverage
        {
            get => _minAverage;
            set
            {
                if (!Set(ref _minAverage, value)) return;
                double parsed = 0;
                bool ok = string.IsNullOrWhiteSpace(value) || NumberInput.TryParse(value, out parsed);
                SetError(nameof(MinAverage), ok ? null : "Введіть число");
                _minAverageValue = ok ? parsed : 0;
                View.Refresh();
            }
        }

        public Student? Selected
        {
            get => _selected;
            set
            {
                if (!Set(ref _selected, value) || value == null) return;
                Name = value.Name;
                Age = value.Age.ToString();
                Mass = value.Mass.ToString("0.0");
                Marks = value.MarksText;
            }
        }

        public ICommand AddCommand { get; }
        public ICommand UpdateCommand { get; }
        public ICommand RemoveCommand { get; }
        public ICommand SortCommand { get; }
        public ICommand SaveCommand { get; }
        public ICommand LoadCommand { get; }

        private Student? ReadForm(int id)
        {
            bool okName = !string.IsNullOrWhiteSpace(Name);
            bool okAge = int.TryParse(Age, out int age) && age is >= MinAge and <= MaxAge;
            bool okMass = NumberInput.TryParse(Mass, out double mass) && mass is >= MinMass and <= MaxMass;
            var marks = new List<int>();
            bool okMarks = true;
            foreach (string part in Marks.Split(new[] { ' ', ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (int.TryParse(part, out int mark) && mark is >= MinMark and <= MaxMark) marks.Add(mark);
                else okMarks = false;
            }
            SetError(nameof(Name), okName ? null : "Введіть ім'я");
            SetError(nameof(Age), okAge ? null : $"Вік {MinAge}–{MaxAge}");
            SetError(nameof(Mass), okMass ? null : $"Маса {MinMass}–{MaxMass} кг");
            SetError(nameof(Marks), okMarks ? null : $"Оцінки {MinMark}–{MaxMark} через пробіл");

            return okName && okAge && okMass && okMarks
                ? new Student { Id = id, Name = Name.Trim(), Age = age, Mass = mass, Marks = marks }
                : null;
        }

        private void Add()
        {
            int id = _group.Students.GetAll().Select(s => s.Id).DefaultIfEmpty(0).Max() + 1;
            if (ReadForm(id) is not { } student) return;
            _group.Students.Add(student);
            Reload($"Додано: {student.Name}");
        }

        private void Update()
        {
            if (Selected == null || ReadForm(Selected.Id) is not { } student) return;
            _group.Students.Update(student);
            Reload($"Змінено: {student.Name}");
        }

        private void Remove()
        {
            if (Selected == null) return;
            string name = Selected.Name;
            _group.Students.Remove(Selected.Id);
            Reload($"Вилучено: {name}");
        }

        private void Sort()
        {
            if (!StudentSorting.Comparisons.TryGetValue(SortKey.Trim(), out var comparison))
            {
                Status = $"Невідома команда сортування «{SortKey}».";
                return;
            }
            View.CustomSort = Comparer<Student>.Create(comparison);
            Status = $"Сортування: {SortKey.Trim().ToLowerInvariant()}";
        }

        private void Reload(string status)
        {
            Selected = null;
            Students.Clear();
            foreach (Student student in _group.Students.GetAll()) Students.Add(student);
            Summary = "За віком: " + string.Join("; ", Students
                .GroupBy(s => s.Age)
                .OrderBy(g => g.Key)
                .Select(g => $"{g.Key} р. — {g.Count()} (сер. бал {g.Average(s => s.AverageMark):0.00})"));
            Status = status;
        }

        private void Save()
        {
            try
            {
                GroupStorage.Save(FileName, _group);
                Status = "Збережено у " + Path.GetFullPath(FileName);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Status = "Не вдалося зберегти: " + ex.Message;
            }
        }

        private void Load()
        {
            try
            {
                _group = GroupStorage.Load(FileName);
                Reload($"Завантажено студентів: {_group.Students.GetAll().Count}");
            }
            catch (FileNotFoundException)
            {
                Status = $"Файл {FileName} ще не створено.";
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException)
            {
                Status = "Не вдалося завантажити: " + ex.Message;
            }
        }
    }
}
