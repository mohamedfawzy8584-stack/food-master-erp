# FOOD MASTER ERP

نظام إدارة أعمال كامل لشركات المواد الغذائية: مخازن، مبيعات، مشتريات، خزينة وبنوك، تقارير، نسخ احتياطي، وسجل تدقيق.

- الواجهة: WPF (ويندوز) بالعربي RTL.
- قاعدة البيانات: SQLite محلية على جهازك، بدون إنترنت وبدون سيرفر.
- نسخة ويندوز مستقلة (self-contained): لا تحتاج تثبيت .NET ولا أي شيء آخر.

## هيكل المشروع

```
src/FoodMasterERP.Core          منطق الأعمال والوصول للبيانات (بدون أي اعتماد على WPF)
src/FoodMasterERP.App           واجهة ويندوز WPF
tests/FoodMasterERP.Tests       اختبارات منطق حقيقية على قاعدة بيانات SQLite
.github/workflows/build.yml     بناء نسخة ويندوز + تشغيل الاختبارات + لقطات الشاشة
installer/                      سكربت Inno Setup لعمل مُثبّت Setup.exe
```

`Core` منفصل تماماً عن `App`، وبالتالي يمكن لأي واجهة أخرى (موبايل أو ويب) أن تستخدم نفس المنطق
عبر `AppServices` بدون إعادة كتابة قواعد العمل. لا يوجد أي شبكة أو مزامنة في هذه النسخة.

## التشغيل

1. فك ضغط `FOOD_MASTER_ERP_windows_x64.zip`.
2. شغّل `FoodMasterERP.exe`.
3. أول تشغيل: أدخل اسم الشركة وبيانات المخزن الأول (لا توجد أي بيانات وهمية أو تجريبية).
4. قاعدة البيانات ونسخها الاحتياطية تُحفظ في `%LOCALAPPDATA%\FoodMasterERP`.

## البناء

```
dotnet publish src/FoodMasterERP.App/FoodMasterERP.App.csproj -c Release -r win-x64 --self-contained true -o publish
```

## الاختبارات

```
dotnet run --project tests/FoodMasterERP.Tests/FoodMasterERP.Tests.csproj -c Release
```

## لقطات الشاشة

```
publish\FoodMasterERP.exe --screenshots screenshots\1280x800 1280x800
```

تُرسم الشاشات الحقيقية (نفس الكود المستخدم في التشغيل) إلى ملفات PNG، مع `manifest.txt` يبيّن كل شاشة نجحت أو فشلت.

## ملاحظات صريحة

- تقرير الأرباح **تقديري** (تكلفة متوسطة مرجّحة) وليس محاسبة ضريبية معتمدة.
- ملفات الخطوط العربية (`fonts/*.ttf`) تُحمّل تلقائياً وقت البناء من مشروع Google Fonts (Amiri) ولا تُخزَّن في المستودع.
- هذه النسخة تعمل على ويندوز فقط. نسخة الموبايل تحتاج واجهة جديدة فوق نفس `Core`.
