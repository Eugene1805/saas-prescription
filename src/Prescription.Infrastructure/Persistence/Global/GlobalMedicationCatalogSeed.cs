using Prescription.Domain.Entities;

namespace Prescription.Infrastructure.Persistence.Global;

public static class GlobalMedicationCatalogSeed
{
    private static readonly DateTimeOffset SeedTimestamp =
        DateTimeOffset.Parse("2026-11-01T12:00:00Z");

    public static IReadOnlyList<GlobalMedication> CreateInitialCatalog() =>
    [
        Med(1, "MED-ANALG-001", "Paracetamol", "Tempra / Tylenol", "500 mg tableta", "Oral", "1 tableta", "Cada 8 horas", "5 dias"),
        Med(2, "MED-ANALG-002", "Paracetamol", "Tempra Jarabe", "3.2 g / 100 ml solucion oral", "Oral", "10 ml", "Cada 6 a 8 horas", "3 dias"),
        Med(3, "MED-ANALG-003", "Ibuprofeno", "Advil / Motrin", "400 mg tableta", "Oral", "1 tableta", "Cada 8 horas con alimentos", "5 dias"),
        Med(4, "MED-ANALG-004", "Naproxeno", "Flanax", "500 mg tableta", "Oral", "1 tableta", "Cada 12 horas con alimentos", "7 dias"),
        Med(5, "MED-ANALG-005", "Ketorolaco", "Dolac", "10 mg tableta", "Oral", "1 tableta", "Cada 6 horas (maximo 5 dias)", "5 dias"),
        Med(6, "MED-ANALG-006", "Diclofenaco", "Voltaren", "100 mg tableta liberacion prolongada", "Oral", "1 tableta", "Cada 24 horas", "7 dias"),
        Med(7, "MED-ANALG-007", "Metamizol sodico", "Neo-Melubrina", "500 mg tableta", "Oral", "1 tableta", "Cada 8 horas si hay fiebre o dolor", "3 dias"),
        Med(8, "MED-ANTIB-001", "Amoxicilina", "Amoxil", "500 mg capsula", "Oral", "1 capsula", "Cada 8 horas", "7 dias"),
        Med(9, "MED-ANTIB-002", "Amoxicilina / Acido clavulanico", "Augmentin", "875/125 mg tableta", "Oral", "1 tableta", "Cada 12 horas", "7 dias"),
        Med(10, "MED-ANTIB-003", "Azitromicina", "Azitrocin", "500 mg tableta", "Oral", "1 tableta", "Cada 24 horas", "3 dias"),
        Med(11, "MED-ANTIB-004", "Ciprofloxacino", "Ciproflox", "500 mg tableta", "Oral", "1 tableta", "Cada 12 horas", "7 dias"),
        Med(12, "MED-ANTIB-005", "Cefalexina", "Keflex", "500 mg capsula", "Oral", "1 capsula", "Cada 8 horas", "7 dias"),
        Med(13, "MED-ANTIB-006", "Ceftriaxona", "Rocephin", "1 g solucion inyectable", "Intramuscular", "1 ampolleta", "Cada 24 horas", "3 dias"),
        Med(14, "MED-ANTIB-007", "Metronidazol", "Flagyl", "500 mg tableta", "Oral", "1 tableta", "Cada 8 horas", "7 dias"),
        Med(15, "MED-ANTIB-008", "Trimetoprima / Sulfametoxazol", "Bactrim", "160/800 mg tableta", "Oral", "1 tableta", "Cada 12 horas", "7 dias"),
        Med(16, "MED-CARD-001", "Losartan", "Cozaar", "50 mg tableta", "Oral", "1 tableta", "Cada 24 horas (manana)", "30 dias"),
        Med(17, "MED-CARD-002", "Losartan", "Cozaar", "100 mg tableta", "Oral", "1 tableta", "Cada 24 horas", "30 dias"),
        Med(18, "MED-CARD-003", "Enalapril", "Renitec", "10 mg tableta", "Oral", "1 tableta", "Cada 12 horas", "30 dias"),
        Med(19, "MED-CARD-004", "Telmisartan", "Micardis", "80 mg tableta", "Oral", "1 tableta", "Cada 24 horas", "30 dias"),
        Med(20, "MED-CARD-005", "Amlodipino", "Norvas", "5 mg tableta", "Oral", "1 tableta", "Cada 24 horas", "30 dias"),
        Med(21, "MED-CARD-006", "Metoprolol", "Lopresor", "100 mg tableta", "Oral", "1/2 tableta", "Cada 12 horas", "30 dias"),
        Med(22, "MED-CARD-007", "Hidroclorotiazida", "Rofucal", "25 mg tableta", "Oral", "1 tableta", "Cada 24 horas (manana)", "30 dias"),
        Med(23, "MED-CARD-008", "Atorvastatina", "Lipitor", "20 mg tableta", "Oral", "1 tableta", "Cada 24 horas (noche)", "30 dias"),
        Med(24, "MED-CARD-009", "Rosuvastatina", "Crestor", "10 mg tableta", "Oral", "1 tableta", "Cada 24 horas (noche)", "30 dias"),
        Med(25, "MED-CARD-010", "Acido acetilsalicilico", "Aspirina Protect", "100 mg tableta recubierta", "Oral", "1 tableta", "Cada 24 horas con comida", "30 dias"),
        Med(26, "MED-CARD-011", "Clopidogrel", "Plavix", "75 mg tableta", "Oral", "1 tableta", "Cada 24 horas", "30 dias"),
        Med(27, "MED-ENDO-001", "Metformina", "Glucophage", "850 mg tableta", "Oral", "1 tableta", "Cada 12 horas con alimentos", "30 dias"),
        Med(28, "MED-ENDO-002", "Metformina liberacion prolongada", "Glucophage XR", "1000 mg tableta LP", "Oral", "1 tableta", "Cada 24 horas con la cena", "30 dias"),
        Med(29, "MED-ENDO-003", "Glibenclamida", "Euglucon", "5 mg tableta", "Oral", "1 tableta", "Antes del desayuno", "30 dias"),
        Med(30, "MED-ENDO-004", "Sitagliptina", "Januvia", "100 mg tableta", "Oral", "1 tableta", "Cada 24 horas", "30 dias"),
        Med(31, "MED-ENDO-005", "Insulina glargina", "Lantus", "100 UI/ml pluma precargada", "Subcutanea", "14 UI", "Cada 24 horas (noche)", "30 dias"),
        Med(32, "MED-ENDO-006", "Levotiroxina sodica", "Eutirox", "100 mcg tableta", "Oral", "1 tableta", "Cada 24 horas en ayuno", "30 dias"),
        Med(33, "MED-GAST-001", "Omeprazol", "Losec", "20 mg capsula", "Oral", "1 capsula", "Cada 24 horas 30 min antes del desayuno", "14 dias"),
        Med(34, "MED-GAST-002", "Pantoprazol", "Pantozol", "40 mg tableta gastrorresistente", "Oral", "1 tableta", "Cada 24 horas antes del desayuno", "14 dias"),
        Med(35, "MED-GAST-003", "Famotidina", "Pepcid", "40 mg tableta", "Oral", "1 tableta", "Cada 24 horas (noche)", "14 dias"),
        Med(36, "MED-GAST-004", "Metoclopramida", "Carnotprim", "10 mg tableta", "Oral", "1 tableta", "Cada 8 horas 20 min antes de alimentos", "5 dias"),
        Med(37, "MED-GAST-005", "Ondansetron", "Zofran", "8 mg tableta", "Oral", "1 tableta", "Cada 8 horas si hay nausea", "3 dias"),
        Med(38, "MED-GAST-006", "Butilhioscina", "Buscapina", "10 mg gragea", "Oral", "1 gragea", "Cada 8 horas si hay dolor colico", "5 dias"),
        Med(39, "MED-GAST-007", "Loperamida", "Imodium", "2 mg capsula", "Oral", "1 capsula", "Despues de cada evacuacion liquida (max 4/dia)", "2 dias"),
        Med(40, "MED-RESP-001", "Salbutamol", "Ventolin", "100 mcg/dosis aerosol inhalador", "Inhalatoria", "2 inhalaciones", "Cada 6 a 8 horas o rescate", "14 dias"),
        Med(41, "MED-RESP-002", "Budesonida", "Pulmicort", "200 mcg/dosis inhalador", "Inhalatoria", "1 inhalacion", "Cada 12 horas (enjuagar boca despues)", "30 dias"),
        Med(42, "MED-RESP-003", "Montelukast", "Singulair", "10 mg tableta", "Oral", "1 tableta", "Cada 24 horas (noche)", "30 dias"),
        Med(43, "MED-ALERG-001", "Loratadina", "Clarityne", "10 mg tableta", "Oral", "1 tableta", "Cada 24 horas", "7 dias"),
        Med(44, "MED-ALERG-002", "Cetirizina", "Zyrtec", "10 mg tableta", "Oral", "1 tableta", "Cada 24 horas (noche)", "7 dias"),
        Med(45, "MED-INFL-001", "Prednisona", "Meticorten", "20 mg tableta", "Oral", "1 tableta", "Cada 24 horas por la manana", "5 dias"),
        Med(46, "MED-INFL-002", "Dexametasona", "Alin", "8 mg / 2 ml solucion inyectable", "Intramuscular", "1 ampolleta", "Dosis unica", "1 dia"),
        Med(47, "MED-NEUR-001", "Gabapentina", "Neurontin", "300 mg capsula", "Oral", "1 capsula", "Cada 8 horas", "30 dias"),
        Med(48, "MED-SUPL-001", "Acido folico", "Afval", "5 mg tableta", "Oral", "1 tableta", "Cada 24 horas", "30 dias"),
        Med(49, "MED-SUPL-002", "Sulfato ferroso", "Hemobion", "200 mg tableta", "Oral", "1 tableta", "Cada 24 horas alejado de lacteos", "30 dias"),
        Med(50, "MED-DERM-001", "Clotrimazol", "Canesten", "1% crema topica 30 g", "Topica", "Capa delgada", "Cada 12 horas en zona afectada", "14 dias"),
    ];

    private static GlobalMedication Med(
        int seq,
        string code,
        string genericName,
        string? commercialName,
        string presentation,
        string route,
        string dose,
        string frequency,
        string duration) =>
        GlobalMedication.ReconstituteSeed(
            Guid.Parse($"95000000-0000-0000-0000-{seq:D12}"),
            code,
            genericName,
            commercialName,
            presentation,
            $"{genericName} {presentation}",
            route,
            dose,
            frequency,
            duration,
            SeedTimestamp);
}
