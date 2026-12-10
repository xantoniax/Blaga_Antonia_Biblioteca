\## 1. Întrebarea



Întrebarea 2: De la câte evaluări recomandările personale bat regula „cele mai populare”? Măsura: precizie@5



\## 2. Rezultatele



Programul 'Biblioteca.Experiment' folosește 'book-ratings.csv' (6.599 de evaluări, 300 de cititori, 39 de cărți).

Toți cititorii au între 18 și 26 de evaluări, așa că am simulat cititori cu puține evaluări: pentru 135 de cititori de test, modelul vede doar primele n evaluări (n = 0, 1, 2, 3, 5, 8, 10, 12, 15), iar restul sunt ascunse.

Pentru fiecare cititor de test recomandăm 5 cărți. Precizia@5 = câte dintre cele 5 cărți apar în evaluările ascunse cu nota ≥ 4, împărțit la 5. Modelul este MatrixFactorization din Î4/Î5 (rank 16, 20 de iterații).



| Configurația | Rezultate (precizie@5, 135 de cititori de test) |

|-|-|

| C1 | R1 (cele mai populare) pentru toți: \*\*0,190\*\* |

| C2 | MatrixFactorization de la ≥ 3 evaluări, altfel R1: \*\*0,381\*\* |

| C3 | MatrixFactorization de la ≥ 10 evaluări, altfel R1: \*\*0,283\*\* |



Precizia pe numărul de evaluări cunoscute (câte 15 cititori pe rând):



| Evaluări cunoscute | R1 | MatrixFactorization | Câștigă |

|-|-|-|-|

| 0 | 0,267 | n/a | R1 (modelul nu cunoaște cititorul) |

| 1 | 0,173 | 0,493 | model |

| 2 | 0,173 | 0,307 | model |

| 3 | 0,240 | 0,507 | model |

| 5 | 0,187 | 0,467 | model |

| 8 | 0,240 | 0,573 | model |

| 10 | 0,227 | 0,520 | model |

| 12 | 0,080 | 0,387 | model |

| 15 | 0,120 | 0,360 | model |



\## 3. Concluzia și implementarea



\* Configurația aleasă: \*\*C2\*\* (MatrixFactorization de la ≥ 3 evaluări, altfel R1) 

&#x20;de ce: are cea mai mare precizie (0,381), de două ori mai mare decât C1 (0,190). Pe aceste date, modelul bate regula „cele mai populare” încă de la prima evaluare; doar pentru un cititor fără nicio evaluare R1 este singura variantă. C3 pierde pentru că folosește R1

&#x20; pentru cititorii cu 1–9 evaluări, deși la ei modelul era deja mai bun. Am ales pragul 3 și nu 1 pentru că fiecare

&#x20; rând din tabel are doar 15 cititori, iar cu 1–2 evaluări rezultatul modelului variază mult (de exemplu 0,307 la 2

&#x20; evaluări); pragul 3 este un compromis prudent și este configurația câștigătoare din experiment.

\* Unde este implementată în aplicație: endpoint-ul 'GET/api/v2/readers/{id}/recommendations' din 'Program.cs'

&#x20; (constanta 'PragEvaluari = 3'). Cititorii cu cel puțin 3 evaluări primesc recomandări MatrixFactorization, ceilalți

&#x20; primesc R1. Răspunsul spune metoda folosită ('method'), numărul de evaluări ale cititorului ('ratings') și pragul

&#x20; ('threshold'); tipul răspunsului este 'RecommendationResponse', în 'Models/RecommendationDto.cs'. Dacă modelul nu cunoaște încă un cititor (a fost antrenat înaintea lui), endpoint-ul trece automat pe R1.

&#x20; Experimentul este în proiectul 'Biblioteca.Experiment/Program.cs'.



\## 4. Folosirea AI



\* Instrumente folosite: Claude

\* La ce pași:  scrierea codului pentru 'Biblioteca.Experiment' și pentru endpoint

