namespace EUforia.Core;

public sealed record Quote(string Text, string Author, string Work);

/// <summary>
/// Zitat des Tages: nur gemeinfreie Werke, jedes Zitat am Originaltext geprüft (Wikisource, Wikiquote).
/// Die polnischen Fassungen fremdsprachiger Zitate sind eigene Übersetzungen, damit keine Übersetzerrechte berührt werden.
/// </summary>
public static class Quotes
{
    public static IReadOnlyList<Quote> All { get; } =
    [
        new("Szlachetne zdrowie, nikt się nie dowie, jako smakujesz, aż się zepsujesz.", "Jan Kochanowski", "Na zdrowie"),
        new("Myślę, więc jestem.", "Kartezjusz", "Rozprawa o metodzie"),
        new("Wszyscy ludzie będą braćmi.", "Friedrich Schiller", "Oda do radości"),
        new("Jesteśmy z takiej materii, z jakiej są sny.", "William Szekspir", "Burza"),
        new("Kropla drąży skałę.", "Owidiusz", "Listy znad Morza Czarnego"),
        new("Miej serce i patrzaj w serce!", "Adam Mickiewicz", "Romantyczność"),
        new("Serce ma swoje racje, których rozum nie zna.", "Blaise Pascal", "Myśli"),
        new("Księga wszechświata jest napisana językiem matematyki.", "Galileusz", "Il Saggiatore"),
        new("Bez muzyki życie byłoby pomyłką.", "Friedrich Nietzsche", "Zmierzch bożyszcz"),
        new("Wędrowcze, nie ma drogi, drogę tworzy się, idąc.", "Antonio Machado", "Pola Kastylii"),
        new("Prawdziwa cnota krytyk się nie boi.", "Ignacy Krasicki", "Monachomachia"),
        new("Kobieta rodzi się wolna i pozostaje równa mężczyźnie w prawach.", "Olympe de Gouges", "Deklaracja praw kobiety i obywatelki"),
        new("Chwytaj dzień, jak najmniej ufając jutru.", "Horacy", "Pieśni"),
        new("Miej odwagę posługiwać się własnym rozumem!", "Immanuel Kant", "Odpowiedź na pytanie: czym jest oświecenie?"),
        new("Zwięzłość jest duszą dowcipu.", "William Szekspir", "Hamlet"),
        new("Mądrość jest córką doświadczenia.", "Leonardo da Vinci", "Myśli"),
        new("Znaj proporcją, mocium panie!", "Aleksander Fredro", "Zemsta"),
        new("Kto nie zna języków obcych, nie wie nic o własnym.", "Johann Wolfgang von Goethe", "Maksymy i refleksje"),
        new("Jestem człowiekiem i nic, co ludzkie, nie jest mi obce.", "Terencjusz", "Sam siebie karzący"),
        new("Trzeba uprawiać nasz ogród.", "Wolter", "Kandyd"),
        new("Nie jestem ptakiem i żadna sieć mnie nie usidli.", "Charlotte Brontë", "Jane Eyre"),
        new("Bo piękno na to jest, by zachwycało do pracy – praca, by się zmartwychwstało.", "Cyprian Kamil Norwid", "Promethidion"),
        new("Musisz zmienić swoje życie.", "Rainer Maria Rilke", "Archaiczny tors Apollina"),
        new("Nie zostaliście stworzeni, by żyć jak zwierzęta, lecz by dążyć do cnoty i wiedzy.", "Dante Alighieri", "Piekło, pieśń XXVI"),
        new("Ludzie uczą się, gdy nauczają.", "Seneka", "Listy moralne do Lucyliusza"),
        new("Największą rzeczą na świecie jest umieć należeć do siebie.", "Michel de Montaigne", "Próby"),
        new("Każdy jest dzieckiem swoich uczynków.", "Miguel de Cervantes", "Don Kichot"),
        new("Niebo gwiaździste nade mną, prawo moralne we mnie.", "Immanuel Kant", "Krytyka praktycznego rozumu"),
        new("Wszyscy leżymy w rynsztoku, ale niektórzy z nas patrzą w gwiazdy.", "Oscar Wilde", "Wachlarz Lady Windermere"),
        new("Szukajcie prawdy jasnego płomienia! Szukajcie nowych, nie odkrytych dróg!", "Adam Asnyk", "Do młodych"),
        new("Miłość zwycięża wszystko.", "Wergiliusz", "Bukoliki"),
        new("Błądzi człowiek, póki dąży.", "Johann Wolfgang von Goethe", "Faust"),
        new("Nadejdzie dzień, gdy wy wszystkie, narody kontynentu, stworzycie europejskie braterstwo.", "Victor Hugo", "Mowa na Kongresie Pokoju, 1849"),
        new("Wszystko jest warte zachodu, jeśli dusza nie jest mała.", "Fernando Pessoa", "Przesłanie"),
        new("Historia nauczycielką życia.", "Cyceron", "O mówcy"),
        new("Człowiek jest tylko trzciną, najsłabszą w przyrodzie, ale jest trzciną myślącą.", "Blaise Pascal", "Myśli"),
        new("Żaden człowiek nie jest wyspą, całością samą w sobie.", "John Donne", "Medytacja XVII"),
        new("Miło szaleć, kiedy czas po temu.", "Jan Kochanowski", "Pieśni"),
        new("Trzeba mieć jeszcze chaos w sobie, aby zrodzić tańczącą gwiazdę.", "Friedrich Nietzsche", "Tako rzecze Zaratustra"),
        new("Ilu ludzi, tyle zdań.", "Terencjusz", "Formion"),
        new("Mądrzejszy ustępuje! Smutna prawda: na niej opiera się panowanie głupoty nad światem.", "Marie von Ebner-Eschenbach", "Aforyzmy"),
        new("Kto zaczął, ma już połowę dzieła za sobą. Odważ się być mądrym: zacznij!", "Horacy", "Listy"),
        new("Wszyscy mamy dość siły, by znosić cudze nieszczęścia.", "François de La Rochefoucauld", "Maksymy"),
        new("Nie ma przyjemności nad czytanie!", "Jane Austen", "Duma i uprzedzenie"),
        new("Człowiek jest w pełni człowiekiem tylko tam, gdzie się bawi.", "Friedrich Schiller", "Listy o estetycznym wychowaniu człowieka"),
        new("Wojna jest słodka dla tych, którzy jej nie znają.", "Erazm z Rotterdamu", "Adagia"),
        new("Razem, młodzi przyjaciele! W szczęściu wszystkiego są wszystkich cele.", "Adam Mickiewicz", "Oda do młodości"),
        new("Wszędzie szukamy tego, co bezwarunkowe, a znajdujemy zawsze tylko rzeczy.", "Novalis", "Pyłki"),
        new("Gdy odkładamy życie na później, ono przemija.", "Seneka", "Listy moralne do Lucyliusza"),
        new("Nie potrafię powiedzieć, czy będzie lepiej, gdy będzie inaczej; ale tyle mogę powiedzieć: musi być inaczej, jeśli ma być dobrze.", "Georg Christoph Lichtenberg", "Zapiski"),
        new("Miłość, która porusza słońce i gwiazdy.", "Dante Alighieri", "Raj, pieśń XXXIII"),
        new("Nie ma bramy, zamka ani rygla, którym moglibyście zamknąć wolność mojego umysłu.", "Virginia Woolf", "Własny pokój"),
        new("Nie wszystek umrę.", "Horacy", "Pieśni"),
        new("Niech człowiek będzie szlachetny, pomocny i dobry!", "Johann Wolfgang von Goethe", "Boskość"),
        new("Należy się modlić o zdrowy umysł w zdrowym ciele.", "Juwenalis", "Satyry"),
        new("Z tak krzywego drewna, z jakiego zrobiony jest człowiek, nie da się wyciosać niczego całkiem prostego.", "Immanuel Kant", "Idea historii powszechnej"),
        new("Nie rzucim ziemi, skąd nasz ród.", "Maria Konopnicka", "Rota"),
        new("Kto wciąż dążąc się trudzi, tego zbawić możemy.", "Johann Wolfgang von Goethe", "Faust"),
        new("Świat jest zmianą, życie – mniemaniem.", "Marek Aureliusz", "Rozmyślania"),
    ];

    /// <summary>Jeden dzień, jedno zdanie: o północy przychodzi następne.</summary>
    public static Quote ForDay(DateOnly day) => All[day.DayNumber % All.Count];
}
