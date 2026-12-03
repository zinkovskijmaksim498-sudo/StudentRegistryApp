using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace StudentRegistryApp
{
    public interface IEntity
    {
        int Id { get; }
    }

    public sealed class Student : IEntity
    {
        public int Id { get; init; }
        public string Name { get; init; } = "";
        public int Age { get; init; }
        public double Mass { get; init; }
        public List<int> Marks { get; init; } = new();

        [JsonIgnore]
        public double AverageMark => Marks.Count == 0 ? 0 : Marks.Average();

        [JsonIgnore]
        public string MarksText => string.Join(" ", Marks);
    }

    public sealed class Repository<T> where T : class, IEntity
    {
        private readonly List<T> _items = new();

        public void Add(T item)
        {
            if (FindById(item.Id) != null) throw new InvalidOperationException($"Id {item.Id} вже існує.");
            _items.Add(item);
        }

        public T? FindById(int id) => _items.FirstOrDefault(i => i.Id == id);

        public IEnumerable<T> Find(Func<T, bool> predicate) => _items.Where(predicate);

        public bool Update(T item)
        {
            int index = _items.FindIndex(i => i.Id == item.Id);
            if (index < 0) return false;
            _items[index] = item;
            return true;
        }

        public bool Remove(int id) => _items.RemoveAll(i => i.Id == id) > 0;

        public IReadOnlyList<T> GetAll() => _items.AsReadOnly();
    }

    public sealed class StudentGroup
    {
        public string Name { get; set; } = "КН";
        public Repository<Student> Students { get; } = new();
    }

    public static class StudentSorting
    {
        private static int ByName(Student x, Student y) => string.Compare(x.Name, y.Name, StringComparison.CurrentCultureIgnoreCase);

        public static IReadOnlyDictionary<string, Comparison<Student>> Comparisons { get; } =
            new Dictionary<string, Comparison<Student>>(StringComparer.OrdinalIgnoreCase)
            {
                ["name"] = ByName,
                ["age"] = (x, y) => x.Age != y.Age ? x.Age.CompareTo(y.Age) : ByName(x, y),
                ["mass"] = (x, y) => x.Mass != y.Mass ? x.Mass.CompareTo(y.Mass) : ByName(x, y),
                ["mark"] = (x, y) => x.AverageMark != y.AverageMark ? x.AverageMark.CompareTo(y.AverageMark) : ByName(x, y),
            };
    }

    public sealed record GroupData(string Name, List<Student> Students);

    public static class GroupStorage
    {
        private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

        public static void Save(string path, StudentGroup group) =>
            File.WriteAllText(path, JsonSerializer.Serialize(new GroupData(group.Name, group.Students.GetAll().ToList()), Options));

        public static StudentGroup Load(string path)
        {
            string json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json)) throw new InvalidDataException("Файл порожній.");
            GroupData? data;
            try { data = JsonSerializer.Deserialize<GroupData>(json); }
            catch (JsonException ex) { throw new InvalidDataException("Файл пошкоджений: " + ex.Message, ex); }
            if (data?.Students == null || data.Students.Any(s => s?.Name == null || s.Marks == null)
                || data.Students.Select(s => s.Id).Distinct().Count() != data.Students.Count)
                throw new InvalidDataException("Файл не містить коректного списку студентів.");

            var group = new StudentGroup { Name = data.Name ?? "" };
            data.Students.ForEach(group.Students.Add);
            return group;
        }
    }
}
