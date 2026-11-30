# Declaración de uso de IA

Para EC4 utilicé Codex para integrar los avances de autenticación y logs de mi RAR con el ejemplo actualizado
del docente, implementar controles por rol y dueño, preparar Docker y ejecutar comprobaciones HTTP.
Las migraciones de roles y los scripts de configuración y pruebas se generaron con este apoyo.
Acepté el uso del perfil de usuario como recurso con dueño porque sigue el ejemplo del docente;
se conservaron los controladores, MySQL y el catálogo de personajes del proyecto.
Los resultados de las pruebas y los pendientes de despliegue se documentan en `informe.md`.

Usé Codex como apoyo puntual para revisar la organización de carpetas, mejorar el formato del código y preparar una lista de comprobaciones para Swagger y MySQL. También lo utilicé como apoyo durante el proceso de revisión y corrección de detalles del catálogo, por ejemplo para verificar campos de personajes, ejemplos de datos, imágenes y migraciones. Acepté la propuesta de separar controladores por responsabilidad porque hace más fácil explicar cada recurso durante la defensa.

También solicité explicaciones sobre la configuración de Secret Manager, las migraciones de Entity Framework Core y el cifrado AES-GCM. Codex generó como apoyo técnico las migraciones de corrección y actualización del catálogo; revisé su contenido, verifiqué que conservaran los datos necesarios y las apliqué en MySQL. Adapté los ejemplos a MySQL Server 8 y descarté alternativas que usaban MariaDB, XAMPP o servicios ajenos a lo avanzado en clase. Corregí los problemas encontrados durante las pruebas, como la configuración de la conexión local, el orden correcto de los parámetros al descifrar y el orden estable de la paginación.

La implementación fue verificada ejecutando las migraciones, revisando los datos guardados en MySQL y probando los endpoints. No hay contraseñas, cadenas de conexión ni claves de cifrado dentro del repositorio. Entiendo el flujo de los controladores, las consultas LINQ de estadísticas, el hash de contraseñas con `PasswordHasher` y el cifrado de campos sensibles con AES-GCM.
