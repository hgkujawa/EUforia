use strict; use warnings; use utf8; use JSON::PP; use Encode qw(encode_utf8);
my $out = shift;
my %P = (
  anna   => ['did:plc:showanna',  'anna.rentenbaer.de',   'Anna Kowalska'],
  tomek  => ['did:plc:showtomek', 'tomek.rentenbaer.de',  'Tomasz Wiśniewski'],
  lena   => ['did:plc:showlena',  'lena.rentenbaer.de',   'Lena Hoffmann'],
  marta  => ['did:plc:showmarta', 'marta.rentenbaer.de',  'Marta Zielińska'],
  jonas  => ['did:plc:showjonas', 'jonas.rentenbaer.de',  'Jonas Becker'],
  sophie => ['did:plc:showsophie','sophie.rentenbaer.de', 'Sophie Martin'],
);
# Die Demo-Sitzung hat diese DID; das eigene Profil soll Anna sein.
$P{anna}[0] = 'did:plc:ooensn4mr5mhznzypvxelfa3';
my %T = (
 pl => {
  p1 => "Zachód słońca nad Bałtykiem w Łebie. Grudzień, zimno, ale warto było 🌅 #Bałtyk #fotografia",
  p1alt => "Słońce zachodzi nad morzem, na pierwszym planie wydma",
  p2 => "Od dziś czytam Eurosky w EUforii. Lekko, szybko i bez reklam. Polecam! 🇪🇺",
  p3 => "Kto jedzie na targi bożonarodzeniowe we Wrocławiu w ten weekend? ☕🎄",
  p4 => "Nowy raport o kolejach nocnych w Europie: coraz więcej połączeń, także z Polski.",
  c4t => "Pociągi nocne wracają do Europy", c4d => "Przegląd nowych połączeń na rok 2027.",
  p5 => "Pierwszy śnieg w Zakopanem! ❄️ #góry",
  r1 => "Piękne kolory! Jakim aparatem?", r2 => "Telefonem, bez filtra 🙂", r3 => "Byłam tam latem, zimą musi być jeszcze ładniej.", r4 => "Zapisuję na listę miejsc na przyszły rok!",
  bio => "Fotografka amatorka z Gdańska. Morze, góry i dobra kawa ☕ Piszę po polsku i trochę po niemiecku.",
  a1 => "Nowy album ze zdjęciami z Pomorza już prawie gotowy 📷",
 },
 de => {
  p1 => "Sonnenuntergang über der Ostsee in Łeba. Dezember, kalt, aber es hat sich gelohnt 🌅 #Ostsee #Fotografie",
  p1alt => "Die Sonne geht über dem Meer unter, im Vordergrund eine Düne",
  p2 => "Ab heute lese ich Eurosky in EUforia. Schlank, schnell und ohne Werbung. Klare Empfehlung! 🇪🇺",
  p3 => "Wer fährt am Wochenende auf den Weihnachtsmarkt in Breslau? ☕🎄",
  p4 => "Neuer Bericht über Nachtzüge in Europa: immer mehr Verbindungen, auch nach Polen.",
  c4t => "Nachtzüge kehren nach Europa zurück", c4d => "Ein Überblick über neue Verbindungen für 2027.",
  p5 => "Erster Schnee in den Alpen! ❄️ #Berge",
  r1 => "Tolle Farben! Mit welcher Kamera?", r2 => "Mit dem Handy, ohne Filter 🙂", r3 => "Ich war im Sommer dort, im Winter muss es noch schöner sein.", r4 => "Kommt auf meine Liste für nächstes Jahr!",
  bio => "Hobbyfotografin aus Danzig. Meer, Berge und guter Kaffee ☕ Ich schreibe auf Polnisch und ein bisschen auf Deutsch.",
  a1 => "Das neue Album mit Bildern aus Pommern ist fast fertig 📷",
 },
 en => {
  p1 => "Sunset over the Baltic Sea in Łeba. December, cold, but so worth it 🌅 #Baltic #photography",
  p1alt => "The sun setting over the sea, with a dune in the foreground",
  p2 => "From today I read Eurosky in EUforia. Lean, fast and no ads. Highly recommended! 🇪🇺",
  p3 => "Who's going to the Christmas market in Wrocław this weekend? ☕🎄",
  p4 => "New report on night trains in Europe: more and more connections, including to Poland.",
  c4t => "Night trains are coming back to Europe", c4d => "An overview of new connections for 2027.",
  p5 => "First snow in the Alps! ❄️ #mountains",
  r1 => "Beautiful colours! Which camera?", r2 => "Just my phone, no filter 🙂", r3 => "I was there in summer, winter must be even nicer.", r4 => "Adding it to my list for next year!",
  bio => "Amateur photographer from Gdańsk. Sea, mountains and good coffee ☕ I post in Polish and a little German.",
  a1 => "The new album with photos from Pomerania is almost done 📷",
 },
);
my $n = 0;
sub author { my $p = $P{$_[0]}; { did => $p->[0], handle => $p->[1], displayName => $p->[2], avatar => "{base}/$_[0].png" } }
sub tags { my $text = shift; my @f; my $bytes = encode_utf8($text);
  while ($text =~ /#(\w+)/g) { my $tag = $1; my $pre = encode_utf8(substr($text, 0, $-[0])); my $len = length(encode_utf8("#$tag"));
    push @f, { index => { byteStart => length($pre), byteEnd => length($pre) + $len }, features => [{ '$type' => 'app.bsky.richtext.facet#tag', tag => $tag }] } }
  \@f }
sub post { my ($who, $text, $hours, $counts, %x) = @_; $n++;
  my @g = gmtime(time - $hours * 3600); my $created = sprintf("%04d-%02d-%02dT%02d:%02d:00Z", $g[5] + 1900, $g[4] + 1, $g[3], $g[2], $g[1]);
  my $p = { uri => "at://$P{$who}[0]/app.bsky.feed.post/show$n", cid => "cidshow$n", author => author($who),
    record => { '$type' => 'app.bsky.feed.post', text => $text, createdAt => $created, langs => [($x{lang} // 'pl') eq 'en' ? 'pl' : $x{lang}], facets => tags($text), ($x{reply} ? (reply => $x{reply}) : ()) },
    replyCount => $counts->[0], repostCount => $counts->[1], likeCount => $counts->[2], quoteCount => 0, indexedAt => $created, viewer => { ($x{liked} ? (like => "at://x/app.bsky.feed.like/$n") : ()) }, labels => [] };
  $p->{embed} = $x{embed} if $x{embed}; $p }
sub save { my ($name, $data) = @_; open my $fh, '>:raw', "$out/$name" or die; print $fh JSON::PP->new->utf8->canonical->pretty->encode($data); close $fh }
for my $lang (qw(pl de en)) {
  my $t = $T{$lang}; $n = 0;
  my $photo = post('marta', $t->{p1}, 1.5, [4, 18, 126], lang => $lang, liked => 1,
    embed => { '$type' => 'app.bsky.embed.images#view', images => [{ thumb => '{base}/sunset.jpg', fullsize => '{base}/sunset.jpg', alt => $t->{p1alt}, aspectRatio => { width => 1600, height => 1000 } }] });
  my @feed = (
    { post => post('tomek', $t->{p2}, 0.3, [12, 31, 204], lang => $lang) },
    { post => $photo },
    { post => post('lena', $t->{p3}, 2.2, [7, 2, 41], lang => $lang), reason => { '$type' => 'app.bsky.feed.defs#reasonRepost', by => author('jonas'), indexedAt => '2026-12-22T11:00:00Z' } },
    { post => post('sophie', $t->{p4}, 3.4, [3, 22, 88], lang => $lang,
      embed => { '$type' => 'app.bsky.embed.external#view', external => { uri => 'https://rentenbaer.de/', title => $t->{c4t}, description => $t->{c4d}, thumb => '{base}/card.jpg' } }) },
    { post => post('jonas', $t->{p5}, 5, [2, 5, 57], lang => $lang) },
  );
  save("app.bsky.feed.getFeed.$lang.json", { feed => \@feed });
  my $root = { uri => $photo->{uri}, cid => $photo->{cid} };
  my $r1 = post('lena', $t->{r1}, 1.2, [1, 0, 9], lang => $lang, reply => { root => $root, parent => $root });
  my $r2 = post('marta', $t->{r2}, 1.1, [0, 0, 6], lang => $lang, reply => { root => $root, parent => { uri => $r1->{uri}, cid => $r1->{cid} } });
  my $r3 = post('sophie', $t->{r3}, 1.0, [0, 0, 4], lang => $lang, reply => { root => $root, parent => $root });
  my $r4 = post('anna', $t->{r4}, 0.8, [0, 0, 3], lang => $lang, reply => { root => $root, parent => $root });
  save("app.bsky.feed.getPostThread.$lang.json", { thread => { '$type' => 'app.bsky.feed.defs#threadViewPost', post => $photo,
    replies => [ { post => $r1, replies => [ { post => $r2, replies => [] } ] }, { post => $r3, replies => [] }, { post => $r4, replies => [] } ] } });
  save("app.bsky.actor.getProfile.$lang.json", { did => $P{anna}[0], handle => $P{anna}[1], displayName => $P{anna}[2], avatar => '{base}/anna.png', banner => '{base}/banner.jpg',
    description => $t->{bio}, followersCount => 312, followsCount => 187, postsCount => 948, viewer => {} });
  save("app.bsky.feed.getAuthorFeed.$lang.json", { feed => [
    { post => post('anna', $t->{a1}, 0.5, [3, 4, 52], lang => $lang) },
    { post => { %$photo, author => author('anna'), uri => "at://$P{anna}[0]/app.bsky.feed.post/showa2" } },
    { post => post('anna', $t->{p3}, 6, [5, 1, 23], lang => $lang) } ] });
}
