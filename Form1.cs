using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace invExperto
{
    public partial class Form1 : Form
    {
        public Form1()
        {
            InitializeComponent();
        }

        private List<Articulo> Inventario()
        {
            var inventario = new List<Articulo>();

            string url = "Server=3.128.144.165; DataBase=DB20182030426; User ID=lizy.bustillo; Password=LB20182030426";

            SqlConnection cnx = new SqlConnection(url);
            SqlDataAdapter adpInv = new SqlDataAdapter("select * from articulo", cnx);

            DataTable tabInv = new DataTable();
            adpInv.Fill(tabInv);

            foreach (DataRow row in tabInv.Rows)
            {
                inventario.Add(new Articulo(row));
            }

            return inventario;
        }

        private void Form1_Load(object sender, EventArgs e)
        {
        }

        private void cmdMotor_Click(object sender, EventArgs e)
        {
            richTextBox1.Clear();

            var inventario = Inventario();
            var motor = new Motor(inventario);

            // Regla 1:
            // Si la existencia es menor que la cantidad mínima,
            // se debe comprar hasta llegar al máximo permitido.
            // El máximo permitido es 3 veces la cantidad mínima.
            motor.nuevaRegla(
                item => item.Existencia < item.Minimo,
                item => $"Artículo {item.Codigo}: Se necesitan comprar {item.Minimo * 3 - item.Existencia} unidades"
            );

            // Regla 2:
            // Si el tiempo cubierto por las existencias es menor
            // que el tiempo de reabastecimiento, hay peligro de desabastecimiento.
            motor.nuevaRegla(
                item => item.Promedio > 0 && item.Existencia / item.Promedio < item.Tiempo,
                item => $"Artículo {item.Codigo}: Peligro de desabastecimiento"
            );

            // Regla 3:
            // Si la existencia es mayor que 3 veces el mínimo,
            // hay demasiadas existencias.
            motor.nuevaRegla(
                item => item.Existencia > item.Minimo * 3,
                item => $"Artículo {item.Codigo}: Tiene demasiadas existencias"
            );

            var conclusiones = motor.Evaluar();

            richTextBox1.AppendText("Las conclusiones obtenidas a partir del motor de inferencia son:\n");

            foreach (var conclusion in conclusiones)
            {
                richTextBox1.AppendText("\n - " + conclusion);
            }
        }

        private async void cmdIA_Click(object sender, EventArgs e)
        {
            try
            {
                richTextBox1.Clear();

                var inventario = Inventario();

                if (inventario.Count == 0)
                {
                    richTextBox1.AppendText("No hay artículos disponibles para evaluar.");
                    return;
                }

                string datosInventario = "";

                foreach (var item in inventario)
                {
                    datosInventario +=
                        $"Código: {item.Codigo}, " +
                        $"Existencia: {item.Existencia}, " +
                        $"Promedio: {item.Promedio}, " +
                        $"Mínimo: {item.Minimo}, " +
                        $"Tiempo: {item.Tiempo}\n";
                }

                string prompt = $@"
Actúa como un sistema experto para evaluar inventarios.

Tu tarea es sustituir la funcionalidad del motor de inferencia programado en clase.

Debes analizar cada artículo del inventario y aplicar exactamente estas reglas:

REGLA 1:
Si la existencia es menor que la cantidad mínima, se debe recomendar comprar hasta llegar al máximo permitido.
El máximo permitido es 3 veces la cantidad mínima.
La fórmula es:
Cantidad a comprar = (Mínimo * 3) - Existencia.

REGLA 2:
Si el tiempo cubierto por las existencias es menor que el tiempo de reabastecimiento, se debe indicar:
Peligro de desabastecimiento.
El tiempo cubierto se calcula así:
Existencia / Promedio.

REGLA 3:
Si la existencia es mayor que 3 veces la cantidad mínima, se debe indicar:
Tiene demasiadas existencias.

Datos del inventario:
{datosInventario}

Instrucciones de respuesta:
- Evalúa todos los artículos.
- Escribe únicamente las conclusiones, sin introducción.
- No escribas frases como: Aquí están las conclusiones.
- Incluye el código del artículo en cada conclusión.
- Si un artículo cumple más de una regla, muestra todas sus conclusiones.
- No expliques el procedimiento.
- No inventes datos.
- Usa exactamente este formato:
- Artículo [Código]: [Conclusión]
- Si ningún artículo cumple reglas, responde exactamente:
No se encontraron conclusiones para el inventario actual.
";

                string resultadoIA = await ConsultarIA(prompt);

                richTextBox1.AppendText("Las conclusiones obtenidas por la IA son:\n\n");
                richTextBox1.AppendText(resultadoIA);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ocurrió un error al evaluar con IA: " + ex.Message);
            }
        }

        private async Task<string> ConsultarIA(string prompt)
        {
            string apiKey = "";

            if (string.IsNullOrEmpty(apiKey))
            {
                return "No se encontró la API Key de Google.";
            }

            using (HttpClient client = new HttpClient())
            {
                var requestBody = new
                {
                    contents = new[]
                    {
                        new
                        {
                            parts = new[]
                            {
                                new
                                {
                                    text = prompt
                                }
                            }
                        }
                    }
                };

                string json = JsonConvert.SerializeObject(requestBody);

                HttpContent content = new StringContent(json, Encoding.UTF8, "application/json");

                string url =
    "https://generativelanguage.googleapis.com/v1beta/models/gemini-2.5-flash:generateContent?key=" + apiKey;

                HttpResponseMessage response = await client.PostAsync(url, content);

                string responseJson = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    return "Error al consultar Gemini:\n" + responseJson;
                }

                JObject data = JObject.Parse(responseJson);

                string texto = data["candidates"]?[0]?["content"]?["parts"]?[0]?["text"]?.ToString();

                if (string.IsNullOrEmpty(texto))
                {
                    return "Gemini no devolvió una respuesta válida.";
                }

                return texto;
            }
        }
    }
}
