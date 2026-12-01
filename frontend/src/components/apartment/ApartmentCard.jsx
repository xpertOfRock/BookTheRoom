import PropertyCard from "../ui/PropertyCard";

function ApartmentCard({ id, name, preview, address, userScore, createdAt, price }) {
  const listedOn = createdAt
    ? `Listed ${new Date(createdAt).toLocaleDateString(undefined, {
        year: "numeric",
        month: "short",
        day: "numeric",
      })}`
    : undefined;

  return (
    <PropertyCard
      to={`/apartments/${id}`}
      image={preview}
      title={name}
      location={address}
      userScore={userScore}
      price={price}
      meta={listedOn}
    />
  );
}

export default ApartmentCard;
