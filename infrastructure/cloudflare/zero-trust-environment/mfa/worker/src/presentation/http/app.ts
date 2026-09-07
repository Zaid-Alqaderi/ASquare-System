import express from "express";

export function createHttpApp() {
	const app = express();

	app.use(express.json());

	app.get("/health", (_request, response) => {
		response.status(200).json({
			status: "healthy",
		});
	});

	return app;
}
